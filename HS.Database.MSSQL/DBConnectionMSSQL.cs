#if MSSQL_MICROSOFT
using Microsoft.Data.SqlClient;
#else
using System.Data.SqlClient;
#endif
using HS.Database.Manager;
using System.Data;
#if !NET20
using System.Threading.Tasks;
#endif
using System.Collections.Generic;
using System;
using HS.Utils.Text;
#if NET20
using DBParamMap = System.Collections.Generic.IDictionary<string, string>;
#else
using DBParamMap = System.Collections.Generic.IReadOnlyDictionary<string, string>;
#endif

namespace HS.Database.Connection
{
    //접속 이슈 해결!!
    //https://github.com/dotnet/runtime/issues/17719
    //서버에 SQL Server 2008 SP3 로 업그레이드하면서 작동함
    public class DBConnectionMSSQL : DBConnectionSQL
    {
        public const int PORT = 1433;
        public const string KIND = "MSSQL";

        DBManagerMSSQL manager;
        private DBConnectionMSSQL(string Server, string ID, string PW, string DB, int Timeout, DBParamMap Param) : base(Server, ID, PW, DB, Timeout, Param)
        {
            this.Param = Param;
            manager = new DBManagerMSSQL(this);
            Connector = new SqlConnection(ConnectionString);
            Attach(Connector, manager);
        }

        // 연결 문자열을 그대로 쓰는 경우 (null 이 아니면 ConnectionString 이 이것을 돌려준다)
        readonly string raw;
        private DBConnectionMSSQL(string ConnectionString, SqlConnectionStringBuilder b) : base(b.DataSource, b.UserID, b.Password, b.InitialCatalog, b.ConnectTimeout, null)
        {
            raw = ConnectionString;
            Connector = new SqlConnection(ConnectionString);
            Attach(Connector, new DBManagerMSSQL(this));
        }
        /// <summary>
        /// 연결 문자열을 그대로 써서 만든다 (열지 않음). 드라이버 설정을 프로그램이 직접 정할 때 쓴다.
        /// Server / ID / DB 속성은 문자열에서 읽은 값이고, 연 뒤의 추가 처리 (스키마 바꾸기 등) 는 하지 않는다.
        /// </summary>
        public static DBConnectionMSSQL FromConnectionString(string ConnectionString)
        {
            if (string.IsNullOrEmpty(ConnectionString)) throw new ArgumentNullException(nameof(ConnectionString));
            return new DBConnectionMSSQL(ConnectionString, new SqlConnectionStringBuilder(ConnectionString));
        }


        public override string ConnectionString
        {
            get
            {
                if (raw != null) return raw;
                int.TryParse(GetParam("Port"), out int port);
                port = port < 1 ? PORT : port;
                var sqlBuilder = new SqlConnectionStringBuilder
                {
                    DataSource = $"{Server},{port}",
                    UserID = ID,
                    Password = PW,
                    ConnectTimeout = Timeout,
                    TrustServerCertificate = true
                };
                if (!StringUtils.IsNullOrWhiteSpace(DB)) sqlBuilder.InitialCatalog = DB;
                if (Param != null)
                {
                    foreach (var pair in Param)
                        if (!string.Equals(pair.Key, "Port", StringComparison.InvariantCultureIgnoreCase)) sqlBuilder.Add(pair.Key, pair.Value);
                }
                return sqlBuilder.ToString();
            }
        }

        public SqlConnection Connector { get; private set; }

        public override string Kind { get { return KIND; } }

        public static implicit operator SqlConnection(DBConnectionMSSQL connection) { return connection.Connector; }
        public static implicit operator DBConnectionMSSQL(SqlConnection connector) { return FromConnector(connector); }

        public static DBConnectionMSSQL FromConnector(SqlConnection connector)
        {
            if (connector == null) return null;

            var builder = new SqlConnectionStringBuilder(connector.ConnectionString);
            var param = DBConnectionUtils.CreateParamDictionary();
            DBConnectionUtils.AddParam(param, "Port", DBConnectionUtils.ExtractPort(builder.DataSource, PORT));

            foreach (var key in builder.Keys)
            {
                var name = key == null ? null : key.ToString();
                if (StringUtils.IsNullOrWhiteSpace(name)) continue;
                if (DBConnectionUtils.IsKey(name, "Data Source", "Server", "User ID", "UserID", "Password", "Initial Catalog", "Database", "Connect Timeout")) continue;
                DBConnectionUtils.AddParam(param, name, builder[name]?.ToString());
            }

            return new DBConnectionMSSQL(DBConnectionUtils.ExtractHost(builder.DataSource), builder.UserID, builder.Password, builder.InitialCatalog, builder.ConnectTimeout, param);
        }

        #region Connect
        public static DBManagerMSSQL Connect(string Server, string ID, string PW, string DB, int Timeout) { return Connect(Server, PORT, ID, PW, DB, Timeout); }
        public static DBManagerMSSQL Connect(string Server, int Port, string ID, string PW, string DB, int Timeout)
        {
            return Connect(Server, ID, PW, DB, Timeout, new Dictionary<string, string>()
            {
                { "Port", Port.ToString() }
            });
        }
        /// <summary>연결을 만들기만 한다 (열지 않음).</summary>
        public static DBConnectionMSSQL Create(string Server, string ID, string PW, string DB, int Timeout, DBParamMap Param = null) => new DBConnectionMSSQL(Server, ID, PW, DB, Timeout, Param);
        public static DBManagerMSSQL Connect(string Server, string ID, string PW, string DB, int Timeout, DBParamMap Param)
        {
            DBConnectionMSSQL conn = new DBConnectionMSSQL(Server, ID, PW, DB, Timeout, Param);
            return (DBManagerMSSQL)conn.Open();
        }

#if !NET20
        public static async Task<DBManagerMSSQL> ConnectAsync(string Server, string ID, string PW, string DB, int Timeout) { return await ConnectAsync(Server, PORT, ID, PW, DB, Timeout); }
        public static async Task<DBManagerMSSQL> ConnectAsync(string Server, int Port, string ID, string PW, string DB, int Timeout)
        {
            return await ConnectAsync(Server, ID, PW, DB, Timeout, new Dictionary<string, string>()
            {
                { "Port", Port.ToString() },
            });
        }
        public static async Task<DBManagerMSSQL> ConnectAsync(string Server, string ID, string PW, string DB, int Timeout, DBParamMap Param)
        {
            DBConnectionMSSQL conn = new DBConnectionMSSQL(Server, ID, PW, DB, Timeout, Param);
            return (DBManagerMSSQL)await conn.OpenAsync();
        }
#endif
        #endregion
    }
}
