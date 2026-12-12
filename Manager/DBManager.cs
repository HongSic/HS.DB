using HS.Database.Command;
using HS.Database.Result;
using System;
#if !NET20
using System.Threading;
using System.Threading.Tasks;
#endif
using HS.Database.Manager;
using System.Data.Common;
using System.Data;
using System.Collections.Generic;
using HS.Utils;

namespace HS.Database
{
    /// <summary>결과의 지금 줄을 값 하나로 바꾼다.</summary>
    public delegate T DBRowMapper<T>(DBResult Row);

    public abstract partial class DBManager : IDisposable
    {
        public abstract DBConnection Connector { get; }
        public virtual string Kind { get { return Dialect.Kind; } }

        /// <summary>이 DB 종류의 SQL 쓰기 규칙.</summary>
        public abstract DBDialect Dialect { get; }

        // 방언으로 넘기는 지름길
        public char StatementPrefix { get { return Dialect.StatementPrefix; } }
        public string GetStatementPrefix() => Dialect.GetStatementPrefix();
        public string GetQuote(string Keyword) => Dialect.GetQuote(Keyword);
        public string GetDBValue(object Value) => Dialect.GetDBValue(Value);
        public string ApplyLimitBuild(string SQLQuery, int Offset, int Count) => Dialect.ApplyLimitBuild(SQLQuery, Offset, Count);

        /// <summary>
        /// 명령 하나가 기다리는 시간 (초). 0 은 끝없이, 음수 (기본) 는 드라이버 기본값.
        /// 이 관리자가 만드는 모든 명령에 적용된다 (명령마다 바꾸려면 <see cref="DBCommand.CommandTimeout"/>).
        /// </summary>
        public virtual int CommandTimeout { get; set; } = -1;

        public abstract DBCommand Prepare(string SQLQuery);

        /// <summary>
        /// 트랜잭션을 연다. 돌려준 객체를 using 으로 감싸고 끝에 Commit 을 부른다 — Commit 없이 닫히면 되돌린다.
        /// 열려 있는 동안 이 관리자의 모든 명령이 그 트랜잭션으로 실행된다. 한 번에 하나만 열 수 있다.
        /// </summary>
        public abstract DBTransaction BeginTransaction();
        public abstract DBTransaction BeginTransaction(IsolationLevel isolation);
        /// <summary>지금 열려 있는 드라이버 트랜잭션 (없으면 null).</summary>
        public abstract DbTransaction Transaction { get; }

        public virtual bool IsTransactionMode => Transaction != null;

        #region ExecuteArea
        #region Execute
        public virtual DBResult Execute(string command) { return Execute(command, null); }
        public abstract DBResult Execute(string SQLQuery, params DBParam[] param);
        #endregion

        #region ExecuteAsync
#if !NET20
        public virtual async Task<DBResult> ExecuteAsync(string command) { return await ExecuteAsync(command, null); }
        public abstract Task<DBResult> ExecuteAsync(string SQLQuery, params DBParam[] param);
#endif
        #endregion

        #region ExecuteNonQuery
        public virtual int ExecuteNonQuery(string command) { return ExecuteNonQuery(command, null); }
        public abstract int ExecuteNonQuery(string SQLQuery, params DBParam[] param);
        #endregion

        #region ExecuteNonQueryAsync
#if !NET20
        public virtual async Task<int> ExecuteNonQueryAsync(string command) { return await ExecuteNonQueryAsync(command, null); }
        public abstract Task<int> ExecuteNonQueryAsync(string SQLQuery, params DBParam[] param);
#endif
        #endregion

        #region ExecuteOnce
        public virtual object ExecuteOnce(string command) { return ExecuteOnce(command, null); }
        public abstract object ExecuteOnce(string SQLQuery, params DBParam[] param);
        #endregion

        #region ExecuteOnceAsync
#if !NET20
        public virtual async Task<object> ExecuteOnceAsync(string command) { return await ExecuteOnceAsync(command, null); }
        public abstract Task<object> ExecuteOnceAsync(string SQLQuery, params DBParam[] param);
#endif
        #endregion
        #endregion

        #region GetJSON
        public virtual string GetJSON(string command, bool Bracket = true) { return GetJSON(command, Bracket, null); }
        public abstract string GetJSON(string SQLQuery, bool Bracket = true, params DBParam[] param);
        #endregion

        #region 취소할 수 있는 비동기 실행
#if !NET20
        // 기본 구현은 취소를 실행 전에만 본다. ADO.NET 관리자 (DBManagerSQL) 는 실행 중에도 취소한다.
        public virtual Task<DBResult> ExecuteAsync(string SQLQuery, CancellationToken Cancel, params DBParam[] param) { Cancel.ThrowIfCancellationRequested(); return ExecuteAsync(SQLQuery, param); }
        public virtual Task<int> ExecuteNonQueryAsync(string SQLQuery, CancellationToken Cancel, params DBParam[] param) { Cancel.ThrowIfCancellationRequested(); return ExecuteNonQueryAsync(SQLQuery, param); }
        public virtual Task<object> ExecuteOnceAsync(string SQLQuery, CancellationToken Cancel, params DBParam[] param) { Cancel.ThrowIfCancellationRequested(); return ExecuteOnceAsync(SQLQuery, param); }
#endif
        #endregion

        #region ExecuteInsert
        /// <summary>
        /// INSERT 와 같은 명령 안에서 방금 넣은 행의 자동 증가 값을 읽는 SQL (지원하지 않는 DBMS 는 null).
        /// <see cref="GetLastInsert"/> 와 달리 다른 명령 / 트리거의 값이 섞이지 않는다.
        /// </summary>
        public string LastInsertSQL => Dialect.LastInsertSQL;
        /// <summary>INSERT 문에 새 행 번호를 읽는 문을 붙인다.</summary>
        protected string BuildInsertSQL(string SQLQuery)
        {
            string last = LastInsertSQL;
            if (last == null) throw new NotSupportedException(Kind + ": 새 행 번호를 INSERT 와 함께 읽을 수 없습니다 (RETURNING ... INTO 와 출력 매개변수를 쓰세요)");
            return SQLQuery.TrimEnd().TrimEnd(';') + "; " + last;
        }
        /// <summary>INSERT 를 실행하고 그 행의 자동 증가 값을 돌려준다 (없으면 null / DBNull).</summary>
        public virtual object ExecuteInsert(string SQLQuery, params DBParam[] param) => ExecuteOnce(BuildInsertSQL(SQLQuery), param);
#if !NET20
        public virtual Task<object> ExecuteInsertAsync(string SQLQuery, params DBParam[] param) => ExecuteOnceAsync(BuildInsertSQL(SQLQuery), param);
        public virtual Task<object> ExecuteInsertAsync(string SQLQuery, CancellationToken Cancel, params DBParam[] param) => ExecuteOnceAsync(BuildInsertSQL(SQLQuery), Cancel, param);
#endif
        #endregion

        /// <summary>
        /// INSERT 를 실행하고 KeyColumn (자동 증가 열) 의 새 값을 돌려준다.
        /// 기본은 <see cref="ExecuteInsert"/> 와 같고, 그것을 지원하지 않는 Oracle 은 RETURNING 열 INTO 로 읽는다.
        /// </summary>
        public virtual object ExecuteInsertKey(string SQLQuery, string KeyColumn, params DBParam[] param) => ExecuteInsert(SQLQuery, param);

        public string GetLastInsert(string Table) => Dialect.GetLastInsert(Table);
        public string GetResetAutoIncrease(string Table) => Dialect.GetResetAutoIncrease(Table);

        #region 한 줄씩 바꿔 읽기
        /// <summary>질의 결과의 줄마다 Map 을 불러 목록으로 만든다.</summary>
        public virtual List<T> Query<T>(string SQLQuery, DBRowMapper<T> Map, params DBParam[] param)
        {
            var list = new List<T>();
            using (var result = Execute(SQLQuery, param)) while (result.MoveNext()) list.Add(Map(result));
            return list;
        }
        /// <summary>첫 줄만 (없으면 T 의 기본값).</summary>
        public virtual T QueryFirst<T>(string SQLQuery, DBRowMapper<T> Map, params DBParam[] param)
        {
            using (var result = Execute(SQLQuery, param)) return result.MoveNext() ? Map(result) : default(T);
        }
        /// <summary>첫 줄 첫 칸을 T 로 (NULL 이거나 줄이 없으면 T 의 기본값).</summary>
        public virtual T ExecuteOnce<T>(string SQLQuery, params DBParam[] param) => DBResult.ConvertTo<T>(ExecuteOnce(SQLQuery, param));
#if !NET20
        public virtual async Task<List<T>> QueryAsync<T>(string SQLQuery, DBRowMapper<T> Map, CancellationToken Cancel, params DBParam[] param)
        {
            var list = new List<T>();
            using (var result = await ExecuteAsync(SQLQuery, Cancel, param).ConfigureAwait(false)) while (result.MoveNext()) list.Add(Map(result));
            return list;
        }
        public virtual Task<List<T>> QueryAsync<T>(string SQLQuery, DBRowMapper<T> Map, params DBParam[] param) => QueryAsync(SQLQuery, Map, CancellationToken.None, param);
        public virtual async Task<T> ExecuteOnceAsync<T>(string SQLQuery, CancellationToken Cancel, params DBParam[] param) => DBResult.ConvertTo<T>(await ExecuteOnceAsync(SQLQuery, Cancel, param).ConfigureAwait(false));
#endif
        #endregion

        public abstract void Dispose();
    }
}
