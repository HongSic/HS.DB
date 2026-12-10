using HS.Utils;
using System;
using System.Collections.Generic;

namespace HS.Database
{
    public class DBDialectPostgreSQL : DBDialect
    {
        public static readonly DBDialectPostgreSQL Instance = new DBDialectPostgreSQL();

        public override string Kind => "PostgreSQL";
        public override string GetQuote(string Keyword) => "\"" + Keyword.Replace("\"", "\"\"") + "\"";
        public override string ApplyLimitBuild(string SQLQuery, int Offset, int Count) => Count > 0 ? $"{SQLQuery} LIMIT {Count} OFFSET {Offset}" : SQLQuery;
        public override string GetLastInsert(string Table) => "SELECT lastval()";
        public override string LastInsertSQL => "SELECT lastval()";
        public override string GetDBValue(object Value)
        {
            if (Value is bool) return (bool)Value ? "TRUE" : "FALSE";
            if (Value is byte[] || Value is List<byte>) return "'\\x" + DBUtils.ToHex((IEnumerable<byte>)Value) + "'::bytea";
            return base.GetDBValue(Value);
        }
    }
}
