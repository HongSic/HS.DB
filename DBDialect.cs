using HS.Utils;
using System;

namespace HS.Database
{
    /// <summary>
    /// DB 종류마다 다른 SQL 쓰기 (따옴표, 쪽 나누기, 새 행 번호, 값 → SQL 글자).
    /// 연결과 무관해서 연결을 열지 않고도 쓴다 (<see cref="DBProvider.Dialect"/>, <see cref="DBManager.Dialect"/>).
    /// </summary>
    public abstract class DBDialect
    {
        /// <summary>종류 이름 (DBConnection.Kind 와 같은 값).</summary>
        public abstract string Kind { get; }

        /// <summary>매개변수 이름 앞에 붙는 글자 (없으면 '\0').</summary>
        public virtual char StatementPrefix { get { return '@'; } }
        public string GetStatementPrefix() => StatementPrefix == '\0' ? null : StatementPrefix.ToString();

        /// <summary>표 / 열 이름을 따옴표로 감싼다.</summary>
        public abstract string GetQuote(string Keyword);
        /// <summary>질의에 쪽 나누기를 붙인다 (Offset 은 0 부터, Count 가 0 이하면 그대로).</summary>
        public abstract string ApplyLimitBuild(string SQLQuery, int Offset, int Count);

        /// <summary>값을 SQL 글자로 (매개변수를 쓰지 않는 Unsafe 계열용).</summary>
        public virtual string GetDBValue(object Value) => DBUtils.GetDBString(Value);

        /// <summary>마지막으로 넣은 행의 자동 증가 값을 읽는 SQL (따로 실행하는 것 — 될 수 있으면 DBManager.ExecuteInsert).</summary>
        public abstract string GetLastInsert(string Table);
        /// <summary>INSERT 와 같은 명령 안에서 새 행 번호를 읽는 SQL (지원하지 않으면 null).</summary>
        public virtual string LastInsertSQL { get { return null; } }
        /// <summary>자동 증가 값을 처음으로 되돌리는 SQL (지원하지 않으면 null).</summary>
        public virtual string GetResetAutoIncrease(string Table) => null;
    }
}
