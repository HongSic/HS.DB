using HS.Utils;
using System;
using System.Collections.Generic;

namespace HS.Database
{
    public class DBDialectSQLite : DBDialect
    {
        public static readonly DBDialectSQLite Instance = new DBDialectSQLite();

        public override string Kind => "SQLite";
        public override string GetQuote(string Keyword) => "\"" + Keyword.Replace("\"", "\"\"") + "\"";
        public override string ApplyLimitBuild(string SQLQuery, int Offset, int Count) => Count > 0 ? $"{SQLQuery} LIMIT {Count} OFFSET {Offset}" : SQLQuery;
        public override string GetLastInsert(string Table) => "SELECT last_insert_rowid()";
        public override string LastInsertSQL => "SELECT last_insert_rowid()";
        /// <summary>AUTOINCREMENT 로 만든 표만 해당한다.</summary>
        public override string GetResetAutoIncrease(string Table) => "DELETE FROM sqlite_sequence WHERE name = " + DBUtils.GetDBString(Table);
        public override string GetDBValue(object Value)
        {
            if (Value is byte[] || Value is List<byte>) return "X'" + DBUtils.ToHex((IEnumerable<byte>)Value) + "'";
            return base.GetDBValue(Value);
        }
    }
}
