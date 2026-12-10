using HS.Database.Manager;
using Microsoft.Data.Sqlite;
using System;
using System.Threading.Tasks;
using DBParamMap = System.Collections.Generic.IReadOnlyDictionary<string, string>;

namespace HS.Database.Connection
{
    /// <summary>
    /// SQLite 파일 하나. Server 가 파일 경로 (":memory:" 는 메모리), DB 와 ID 는 쓰지 않는다.
    /// PW 는 암호화된 파일 (SQLCipher 를 넣어 빌드한 경우) 에만 준다.
    /// </summary>
    public class DBConnectionSQLite : DBConnectionSQL
    {
        public const int PORT = 0;
        public const string KIND = "SQLite";

        private DBConnectionSQLite(string Server, string ID, string PW, string DB, int Timeout, DBParamMap Param) : base(Server, ID, PW, DB, Timeout, Param)
        {
            this.Param = Param;
            Connector = new SqliteConnection(ConnectionString);
            Attach(Connector, new DBManagerSQLite(this));
        }

        // 연결 문자열을 그대로 쓰는 경우 (null 이 아니면 ConnectionString 이 이것을 돌려준다)
        readonly string raw;
        private DBConnectionSQLite(string ConnectionString, SqliteConnectionStringBuilder b) : base(b.DataSource, null, b.Password, null, b.DefaultTimeout, null)
        {
            raw = ConnectionString;
            Connector = new SqliteConnection(ConnectionString);
            Attach(Connector, new DBManagerSQLite(this));
        }
        /// <summary>
        /// 연결 문자열을 그대로 써서 만든다 (열지 않음). 드라이버 설정을 프로그램이 직접 정할 때 쓴다.
        /// Server / ID / DB 속성은 문자열에서 읽은 값이고, 연 뒤의 추가 처리 (스키마 바꾸기 등) 는 하지 않는다.
        /// </summary>
        public static DBConnectionSQLite FromConnectionString(string ConnectionString)
        {
            if (string.IsNullOrEmpty(ConnectionString)) throw new ArgumentNullException(nameof(ConnectionString));
            return new DBConnectionSQLite(ConnectionString, new SqliteConnectionStringBuilder(ConnectionString));
        }

        public override string ConnectionString
        {
            get
            {
                if (raw != null) return raw;
                var builder = new SqliteConnectionStringBuilder { DataSource = Server };
                if (!string.IsNullOrEmpty(PW)) builder.Password = PW;
                if (Timeout > 0) builder.DefaultTimeout = Timeout;
                if (Param != null) foreach (var pair in Param)
                {
                    if (string.Equals(pair.Key, "Port", StringComparison.OrdinalIgnoreCase)) continue;
                    builder[pair.Key] = pair.Value;
                }
                return builder.ToString();
            }
        }
        public SqliteConnection Connector { get; private set; }
        public override string Kind { get { return KIND; } }

        /// <summary>연결을 만들기만 한다 (열지 않음).</summary>
        public static DBConnectionSQLite Create(string Server, string ID, string PW, string DB, int Timeout, DBParamMap Param = null) => new DBConnectionSQLite(Server, ID, PW, DB, Timeout, Param);

        /// <summary>파일을 연다 (없으면 만든다).</summary>
        public static DBManagerSQLite Connect(string Path, string Password = null, int Timeout = 0, DBParamMap Param = null) => (DBManagerSQLite)Create(Path, null, Password, null, Timeout, Param).Open();
        public static async Task<DBManagerSQLite> ConnectAsync(string Path, string Password = null, int Timeout = 0, DBParamMap Param = null) => (DBManagerSQLite)await Create(Path, null, Password, null, Timeout, Param).OpenAsync().ConfigureAwait(false);
    }
}
