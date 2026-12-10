using HS.Database.Connection;

namespace HS.Database.Manager
{
    public class DBManagerPostgreSQL : DBManagerSQL
    {
        internal DBManagerPostgreSQL(DBConnectionPostgreSQL Connector) : base(Connector) { }

        public override string GetQuote(string Keyword) => "\"" + Keyword.Replace("\"", "\"\"") + "\"";
        public override string ApplyLimitBuild(string SQLQuery, int Offset, int Count) => Count > 0 ? $"{SQLQuery} LIMIT {Count} OFFSET {Offset}" : SQLQuery;

        public override string GetLastInsert(string Table) => "SELECT lastval()";
        public override string LastInsertSQL => "SELECT lastval()";

        public override string GetDBValue(object Value)
        {
            if (Value is bool) return (bool)Value ? "TRUE" : "FALSE";
            if (Value is byte[] || Value is System.Collections.Generic.List<byte>) return "'\\x" + HS.Utils.DBUtils.ToHex((System.Collections.Generic.IEnumerable<byte>)Value) + "'::bytea";
            return base.GetDBValue(Value);
        }
    }
}
