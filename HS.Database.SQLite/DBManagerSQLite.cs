using HS.Database.Connection;

namespace HS.Database.Manager
{
    public class DBManagerSQLite : DBManagerSQL
    {
        public override DBDialect Dialect => DBDialectSQLite.Instance;

        internal DBManagerSQLite(DBConnectionSQLite Connector) : base(Connector) { }


        /// <summary>드라이버 연결 (사용자 함수 등록 등 SQLite 만의 기능용).</summary>
        public Microsoft.Data.Sqlite.SqliteConnection SqliteConnector => (Microsoft.Data.Sqlite.SqliteConnection)DbConnector;


    }
}
