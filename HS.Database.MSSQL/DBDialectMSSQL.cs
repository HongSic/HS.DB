using HS.Utils;
using System;
using System.Collections.Generic;

namespace HS.Database
{
    public class DBDialectMSSQL : DBDialect
    {
        public static readonly DBDialectMSSQL Instance = new DBDialectMSSQL();

        public override string Kind => "MSSQL";
        public override string GetQuote(string Keyword) => $"[{Keyword}]";
        /// <summary>MSSQL (2012~). ORDER BY 가 있는 질의여야 한다.</summary>
        public override string ApplyLimitBuild(string SQLQuery, int Offset, int Count) => Count > 0 ? $"{SQLQuery} OFFSET {Offset} ROWS FETCH NEXT {Count} ROWS ONLY" : SQLQuery;
        /// <summary>따로 실행하는 질의라서 @@identity (트리거가 넣은 행의 값이 올 수 있다 — 될 수 있으면 ExecuteInsert).</summary>
        public override string GetLastInsert(string Table) => "select @@identity";
        public override string LastInsertSQL => "SELECT SCOPE_IDENTITY()";
    }
}
