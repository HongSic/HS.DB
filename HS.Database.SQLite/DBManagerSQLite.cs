using HS.Database.Connection;

namespace HS.Database.Manager
{
    public class DBManagerSQLite : DBManagerSQL
    {
        internal DBManagerSQLite(DBConnectionSQLite Connector) : base(Connector) { }

        public override string GetQuote(string Keyword) => "\"" + Keyword.Replace("\"", "\"\"") + "\"";
        public override string ApplyLimitBuild(string SQLQuery, int Offset, int Count) => Count > 0 ? $"{SQLQuery} LIMIT {Count} OFFSET {Offset}" : SQLQuery;

        /// <summary>드라이버 연결 (사용자 함수 등록 등 SQLite 만의 기능용).</summary>
        public Microsoft.Data.Sqlite.SqliteConnection SqliteConnector => (Microsoft.Data.Sqlite.SqliteConnection)DbConnector;

        public override string GetLastInsert(string Table) => "SELECT last_insert_rowid()";
        public override string LastInsertSQL => "SELECT last_insert_rowid()";
        /// <summary>AUTOINCREMENT 로 만든 표만 해당한다.</summary>
        public override string GetResetAutoIncrease(string Table) => "DELETE FROM sqlite_sequence WHERE name = " + HS.Utils.DBUtils.GetDBString(Table);

        public override string GetDBValue(object Value)
        {
            if (Value is byte[] || Value is System.Collections.Generic.List<byte>) return "X'" + HS.Utils.DBUtils.ToHex((System.Collections.Generic.IEnumerable<byte>)Value) + "'";
            return base.GetDBValue(Value);
        }
    }
}
