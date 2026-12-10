using HS.Utils;
using System;
using System.Collections.Generic;

namespace HS.Database
{
    public class DBDialectMySQL : DBDialect
    {
        public static readonly DBDialectMySQL Instance = new DBDialectMySQL();

        public override string Kind => "MySQL";
        public override string GetQuote(string Keyword) => $"`{Keyword}`";
        public override string ApplyLimitBuild(string SQLQuery, int Offset, int Count) => Count > 0 ? $"{SQLQuery} LIMIT {Offset}, {Count}" : SQLQuery;
        public override string GetLastInsert(string Table) => "SELECT LAST_INSERT_ID()";
        public override string LastInsertSQL => "SELECT LAST_INSERT_ID()";
        public override string GetResetAutoIncrease(string Table) => $"ALTER TABLE {Table} AUTO_INCREMENT=1";
        // MySQL / MariaDB 는 글자 안의 역슬래시가 탈출 문자다
        public override string GetDBValue(object Value) => DBUtils.GetDBString(Value, true);
    }
}
