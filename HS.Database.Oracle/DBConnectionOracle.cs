using System;
using HS.Database.Manager;
using HS.Utils.Text;
using Oracle.ManagedDataAccess.Client;
using System.Collections.Generic;
using System.Data;
using System.Threading.Tasks;
#if NET20
using DBParamMap = System.Collections.Generic.IDictionary<string, string>;
#else
using DBParamMap = System.Collections.Generic.IReadOnlyDictionary<string, string>;
#endif

namespace HS.Database.Connection
{
    public class DBConnectionOracle : DBConnectionSQL
    {
        public const int PORT = 1521;
        public const string KIND = "Oracle";

        DBManagerOracle manager;
        private DBConnectionOracle(string Server, string ID, string PW, string DB, int Timeout, DBParamMap Param) : base(Server, ID, PW, DB, Timeout, Param)
        {
            this.Param = Param;
            manager = new DBManagerOracle(this);
            Connector = new OracleConnection(ConnectionString);
            Attach(Connector, manager);
        }

        // 연결 문자열을 그대로 쓰는 경우 (null 이 아니면 ConnectionString 이 이것을 돌려준다)
        readonly string raw;
        private DBConnectionOracle(string ConnectionString, OracleConnectionStringBuilder b) : base(b.DataSource, b.UserID, b.Password, null, b.ConnectionTimeout, null)
        {
            raw = ConnectionString;
            Connector = new OracleConnection(ConnectionString);
            Attach(Connector, new DBManagerOracle(this));
        }
        /// <summary>
        /// 연결 문자열을 그대로 써서 만든다 (열지 않음). 드라이버 설정을 프로그램이 직접 정할 때 쓴다.
        /// Server / ID / DB 속성은 문자열에서 읽은 값이고, 연 뒤의 추가 처리 (스키마 바꾸기 등) 는 하지 않는다.
        /// </summary>
        public static DBConnectionOracle FromConnectionString(string ConnectionString)
        {
            if (string.IsNullOrEmpty(ConnectionString)) throw new ArgumentNullException(nameof(ConnectionString));
            return new DBConnectionOracle(ConnectionString, new OracleConnectionStringBuilder(ConnectionString));
        }

        public override string ConnectionString
        {
            get
            {
                if (raw != null) return raw;
                int.TryParse(GetParam("Port"), out int Port);
                string ConnectData = null;
                if (!string.IsNullOrEmpty(GetParam("SID"))) ConnectData = string.Format("(CONNECT_DATA =(SID = {0}))", GetParam("SID"));
                else if (!string.IsNullOrEmpty(GetParam("SERVICE_NAME"))) ConnectData = string.Format("(CONNECT_DATA =(SERVICE_NAME = {0}))", GetParam("SERVICE_NAME"));

                string dataSourceFormat = string.Format(@"(DESCRIPTION =(ADDRESS_LIST =(ADDRESS = (PROTOCOL = TCP)(HOST = {0})(PORT = {1}))){2})",
                    Server,
                    Port < 1 ? 1521 : Port,
                    ConnectData);

                var sqlBuilder = new OracleConnectionStringBuilder
                {
                    DataSource = dataSourceFormat,
                    UserID = ID,
                    Password = PW,

                    ConnectionTimeout = Timeout,
                };
                if (Param != null) foreach (var pair in Param)
                    if (pair.Key.ToUpper() != "PORT" && pair.Key.ToUpper() != "SID" && pair.Key.ToUpper() != "SERVICE_NAME") sqlBuilder.Add(pair.Key.ToUpper(), pair.Value);
                return sqlBuilder.ToString();
            }
        }
        public OracleConnection Connector { get; private set; }

        public override string Kind { get { return KIND; } }

        /// <summary>DB (스키마) 를 줬으면 연 뒤 그 스키마로 바꾼다.</summary>
        protected override void OnOpened()
        {
            if (StringUtils.IsNullOrWhiteSpace(DB)) return;
            using (var cm = Connector.CreateCommand())
            {
                cm.CommandText = $"ALTER SESSION SET CURRENT_SCHEMA = {DB}";
                cm.ExecuteNonQuery();
            }
        }
        protected override async Task OnOpenedAsync()
        {
            if (StringUtils.IsNullOrWhiteSpace(DB)) return;
            using (var cm = Connector.CreateCommand())
            {
                cm.CommandText = $"ALTER SESSION SET CURRENT_SCHEMA = {DB}";
                await cm.ExecuteNonQueryAsync().ConfigureAwait(false);
            }
        }

        public static implicit operator OracleConnection(DBConnectionOracle connection) { return connection.Connector; }
        public static implicit operator DBConnectionOracle(OracleConnection connector) { return FromConnector(connector); }

        public static DBConnectionOracle FromConnector(OracleConnection connector)
        {
            if (connector == null) return null;

            var builder = new OracleConnectionStringBuilder(connector.ConnectionString);
            var dataSource = builder.DataSource;
            string host;
            int port;
            string serviceName;

            if (!string.IsNullOrWhiteSpace(dataSource) && dataSource.TrimStart().StartsWith("("))
            {
                ParseTNSString(dataSource, PORT, out host, out port, out serviceName);
            }
            else
            {
                DBConnectionUtils.ParseOracleDataSource(dataSource, PORT, out host, out port, out serviceName);
            }

            var param = DBConnectionUtils.CreateParamDictionary();
            DBConnectionUtils.AddParam(param, "Port", port);

            if (!string.IsNullOrWhiteSpace(serviceName))
            {
                DBConnectionUtils.AddParam(param, "SERVICE_NAME", serviceName);
            }

            foreach (var key in builder.Keys)
            {
                var name = key == null ? null : key.ToString();
                if (string.IsNullOrWhiteSpace(name)) continue;
                if (DBConnectionUtils.IsKey(name, "Data Source", "User ID", "UserID", "Password", "Connection Timeout", "TnsAdmin")) continue;
                DBConnectionUtils.AddParam(param, name, builder[name]?.ToString());
            }

            return new DBConnectionOracle(host, builder.UserID, builder.Password, string.Empty, builder.ConnectionTimeout, param);
        }

        private static void ParseTNSString(string tns, int defaultPort, out string host, out int port, out string serviceName)
        {
            host = string.Empty;
            port = defaultPort;
            serviceName = string.Empty;

            if (string.IsNullOrWhiteSpace(tns)) return;

            var hostValue = ExtractTnsValue(tns, "HOST");
            var portValue = ExtractTnsValue(tns, "PORT");
            var serviceValue = ExtractTnsValue(tns, "SERVICE_NAME");
            var sidValue = ExtractTnsValue(tns, "SID");

            if (!string.IsNullOrWhiteSpace(hostValue)) host = hostValue;
            if (!string.IsNullOrWhiteSpace(portValue) && int.TryParse(portValue, out var parsed) && parsed > 0) port = parsed;
            if (!string.IsNullOrWhiteSpace(serviceValue)) serviceName = serviceValue;
            else if (!string.IsNullOrWhiteSpace(sidValue)) serviceName = sidValue;
        }

        private static string ExtractTnsValue(string tns, string key)
        {
            if (string.IsNullOrWhiteSpace(tns) || string.IsNullOrWhiteSpace(key)) return string.Empty;

            var upper = tns.ToUpperInvariant();
            var target = key.ToUpperInvariant() + "=";
            var index = upper.IndexOf(target, StringComparison.Ordinal);
            if (index < 0) return string.Empty;

            var start = index + target.Length;
            var end = start;
            while (end < tns.Length)
            {
                var ch = tns[end];
                if (ch == ')' || ch == '(') break;
                end++;
            }

            if (end <= start) return string.Empty;
            return tns.Substring(start, end - start).Trim();
        }

        #region Connect
        public static DBManagerOracle ConnectTNS(string Server, string TNSDirectory, int Port, string ID, string PW, string DB, int Timeout)
        {
            return ConnectRaw(Server, ID, PW, DB, Timeout, new Dictionary<string, string>()
            {
                { "Port", Port.ToString() },
                { "TnsAdmin", TNSDirectory },
            });
        }
        public static DBManagerOracle ConnectSID(string Server, string SID, int Port, string ID, string PW, string DB, int Timeout)
        {
            return ConnectRaw(Server, ID, PW, DB, Timeout, new Dictionary<string, string>()
            {
                { "Port", Port.ToString() },
                { "SID", SID },
            });
        }
        public static DBManagerOracle ConnectServiceName(string Server, string ServiceName, int Port, string ID, string PW, string DB, int Timeout)
        {
            return ConnectRaw(Server, ID, PW, DB, Timeout, new Dictionary<string, string>()
            {
                { "Port", Port.ToString() },
                { "SERVICE_NAME", ServiceName },
            });
        }
        /// <summary>연결을 만들기만 한다 (열지 않음).</summary>
        public static DBConnectionOracle Create(string Server, string ID, string PW, string DB, int Timeout, DBParamMap Param = null) => new DBConnectionOracle(Server, ID, PW, DB, Timeout, Param);
        public static DBManagerOracle ConnectRaw(string Server, string ID, string PW, string DB, int Timeout, DBParamMap Param)
        {
            var conn = new DBConnectionOracle(Server, ID, PW, DB, Timeout, Param);
            return (DBManagerOracle)conn.Open();
        }

        public static async Task<DBManagerOracle> ConnectTNSAsync(string Server, string TNSDirectory, int Port, string ID, string PW, string DB, int Timeout)
        {
            return await ConnectRawAsync(Server, ID, PW, DB, Timeout, new Dictionary<string, string>()
            {
                { "Port", Port.ToString() },
                { "TnsAdmin", TNSDirectory },
            });
        }
        public static async Task<DBManagerOracle> ConnectSIDAsync(string Server, string SID, int Port, string ID, string PW, string DB, int Timeout)
        {
            return await ConnectRawAsync(Server, ID, PW, DB, Timeout, new Dictionary<string, string>()
            {
                { "Port", Port.ToString() },
                { "SID", SID },
            });
        }
        public static async Task<DBManagerOracle> ConnectServiceNameAsync(string Server, string ServiceName, int Port, string ID, string PW, string DB, int Timeout)
        {
            return await ConnectRawAsync(Server, ID, PW, DB, Timeout, new Dictionary<string, string>()
            {
                { "Port", Port.ToString() },
                { "SERVICE_NAME", ServiceName },
            });
        }
        public static async Task<DBManagerOracle> ConnectRawAsync(string Server, string ID, string PW, string DB, int Timeout, DBParamMap Param)
        {
            DBConnectionOracle conn = new DBConnectionOracle(Server, ID, PW, DB, Timeout, Param);
            return (DBManagerOracle)await conn.OpenAsync();
        }
        #endregion
    }
}
