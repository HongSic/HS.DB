using HS.Utils;
using System;
using System.Collections.Generic;

namespace HS.Database
{
    public class DBDialectOracle : DBDialect
    {
        public override string Kind => "Oracle";
        public override char StatementPrefix => ':';
        /// <summary>표 / 열 이름에 따옴표를 붙일지 (기본 false: Oracle 은 따옴표를 붙이면 대소문자를 가린다).</summary>
        public bool EnableQuote { get; set; } = false;
        public override string GetQuote(string Keyword) => EnableQuote ? $"\"{Keyword}\"" : Keyword;
        /// <summary>ROWNUM 방식 (모든 판). Offset 은 0 부터 (다른 DBMS 와 같게).</summary>
        public override string ApplyLimitBuild(string SQLQuery, int Offset, int Count)
        {
            return Count > 0 ? $"SELECT * FROM (SELECT a.*, ROWNUM rnum FROM ({SQLQuery}) a WHERE ROWNUM <= {Count + Offset}) WHERE rnum > {Offset}" : SQLQuery;
        }
        /// <summary>
        /// Oracle 에는 "마지막으로 넣은 값" 을 읽는 공통 질의가 없다.
        /// DBManager.ExecuteInsertKey (INSERT ... RETURNING 열 INTO) 를 쓰거나 시퀀스이름.CURRVAL 을 직접 읽는다.
        /// </summary>
        public override string GetLastInsert(string Table) { throw new NotSupportedException("Oracle: ExecuteInsertKey (RETURNING 열 INTO) 또는 시퀀스.CURRVAL 을 쓰세요"); }
        public override string GetDBValue(object Value)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            // 글자 → 날짜 바꾸기는 세션 설정 (NLS) 을 타므로 리터럴로 쓴다
            if (Value is DateTime) return "TIMESTAMP '" + ((DateTime)Value).ToString("yyyy-MM-dd HH:mm:ss.fff", inv) + "'";
            if (Value is DateTimeOffset) return "TIMESTAMP '" + ((DateTimeOffset)Value).ToString("yyyy-MM-dd HH:mm:ss.fff zzz", inv) + "'";
            if (Value is byte[] || Value is List<byte>) return "HEXTORAW('" + DBUtils.ToHex((IEnumerable<byte>)Value) + "')";
            return base.GetDBValue(Value);
        }
    }
}
