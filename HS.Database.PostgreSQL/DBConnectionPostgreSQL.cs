using HS.Database.Manager;
using Npgsql;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using DBParamMap = System.Collections.Generic.IReadOnlyDictionary<string, string>;

namespace HS.Database.Connection
{
    public class DBConnectionPostgreSQL : DBConnectionSQL
    {
        public const int PORT = 5432;
        public const string KIND = "PostgreSQL";

        private DBConnectionPostgreSQL(string Server, string ID, string PW, string DB, int Timeout, DBParamMap Param) : base(Server, ID, PW, DB, Timeout, Param)
        {
            this.Param = Param;
            Connector = new NpgsqlConnection(ConnectionString);
            Attach(Connector, new DBManagerPostgreSQL(this));
        }

        // 연결 문자열을 그대로 쓰는 경우 (null 이 아니면 ConnectionString 이 이것을 돌려준다)
        readonly string raw;
        private DBConnectionPostgreSQL(string ConnectionString, NpgsqlConnectionStringBuilder b) : base(b.Host, b.Username, b.Password, b.Database, b.Timeout, null)
        {
            raw = ConnectionString;
            Connector = new NpgsqlConnection(ConnectionString);
            Attach(Connector, new DBManagerPostgreSQL(this));
        }
        /// <summary>
        /// 연결 문자열을 그대로 써서 만든다 (열지 않음). 드라이버 설정을 프로그램이 직접 정할 때 쓴다.
        /// Server / ID / DB 속성은 문자열에서 읽은 값이고, 연 뒤의 추가 처리 (스키마 바꾸기 등) 는 하지 않는다.
        /// </summary>
        public static DBConnectionPostgreSQL FromConnectionString(string ConnectionString)
        {
            if (string.IsNullOrEmpty(ConnectionString)) throw new ArgumentNullException(nameof(ConnectionString));
            return new DBConnectionPostgreSQL(ConnectionString, new NpgsqlConnectionStringBuilder(ConnectionString));
        }

        public override string ConnectionString
        {
            get
            {
                if (raw != null) return raw;
                var builder = new NpgsqlConnectionStringBuilder
                {
                    Host = Server,
                    Port = PORT,
                    Username = ID,
                    Password = PW,
                    Database = DB,
                };
                if (Timeout > 0) builder.Timeout = Timeout;
                if (Param != null) foreach (var pair in Param)
                {
                    if (string.Equals(pair.Key, "Port", StringComparison.OrdinalIgnoreCase))
                    {
                        int port;
                        int.TryParse(pair.Value, out port);
                        builder.Port = port < 1 ? PORT : port;
                    }
                    else builder[pair.Key] = pair.Value;
                }
                return builder.ToString();
            }
        }
        public NpgsqlConnection Connector { get; private set; }
        public override string Kind { get { return KIND; } }

        /// <summary>연결을 만들기만 한다 (열지 않음).</summary>
        public static DBConnectionPostgreSQL Create(string Server, string ID, string PW, string DB, int Timeout, DBParamMap Param = null) => new DBConnectionPostgreSQL(Server, ID, PW, DB, Timeout, Param);

        public static DBManagerPostgreSQL Connect(string Server, string ID, string PW, string DB, int Timeout) => Connect(Server, PORT, ID, PW, DB, Timeout);
        public static DBManagerPostgreSQL Connect(string Server, int Port, string ID, string PW, string DB, int Timeout) => Connect(Server, ID, PW, DB, Timeout, new Dictionary<string, string> { { "Port", Port.ToString() } });
        public static DBManagerPostgreSQL Connect(string Server, string ID, string PW, string DB, int Timeout, DBParamMap Param) => (DBManagerPostgreSQL)Create(Server, ID, PW, DB, Timeout, Param).Open();

        public static Task<DBManagerPostgreSQL> ConnectAsync(string Server, string ID, string PW, string DB, int Timeout) => ConnectAsync(Server, PORT, ID, PW, DB, Timeout);
        public static Task<DBManagerPostgreSQL> ConnectAsync(string Server, int Port, string ID, string PW, string DB, int Timeout) => ConnectAsync(Server, ID, PW, DB, Timeout, new Dictionary<string, string> { { "Port", Port.ToString() } });
        public static async Task<DBManagerPostgreSQL> ConnectAsync(string Server, string ID, string PW, string DB, int Timeout, DBParamMap Param) => (DBManagerPostgreSQL)await Create(Server, ID, PW, DB, Timeout, Param).OpenAsync().ConfigureAwait(false);
    }
}
