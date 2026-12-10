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
using HS.Utils;

namespace HS.Database
{
    public abstract class DBManager : IDisposable
    {
        public abstract DBConnection Connector { get; }
        public virtual string Kind { get { return Connector.Kind; } }

        /// <summary>
        /// Prepare (Statement) 를 사용시 접두어
        /// </summary>
        public virtual char StatementPrefix { get { return '@'; } }
        public abstract string GetQuote(string Keyword);

        public string GetStatementPrefix() => StatementPrefix == '\0' ? null : StatementPrefix.ToString();
        public virtual string GetDBValue(object Value) => DBUtils.GetDBString(Value);
        /// <summary>
        /// Add LIMIT / OFFSET Query
        /// </summary>
        /// <param name="SQLQuery"></param>
        /// <param name="Offset"></param>
        /// <param name="Count"></param>
        /// <returns></returns>
        public abstract string ApplyLimitBuild(string SQLQuery, int Offset, int Count);

        /// <summary>
        /// 명령 하나가 기다리는 시간 (초). 0 은 끝없이, 음수 (기본) 는 드라이버 기본값.
        /// 이 관리자가 만드는 모든 명령에 적용된다 (명령마다 바꾸려면 <see cref="DBCommand.CommandTimeout"/>).
        /// </summary>
        public virtual int CommandTimeout { get; set; } = -1;

        public abstract DBCommand Prepare(string SQLQuery);

        public abstract void StartTransaction();
        public abstract void StartTransaction(IsolationLevel isolation);
        public abstract void CommitTransaction();
        public abstract void RollbackTransaction();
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
        public virtual string LastInsertSQL => null;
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
        /// DBMS 별 LastInsertQuery 반환 (따로 실행하는 SQL — 될 수 있으면 <see cref="ExecuteInsert"/>)
        /// </summary>
        /// <param name="Table"></param>
        /// <returns></returns>
        public abstract string GetLastInsert(string Table);

        /// <summary>
        /// 자동 증가 값을 처음으로 되돌리는 SQL (지원하지 않는 DBMS 는 null)
        /// </summary>
        public virtual string GetResetAutoIncrease(string Table) => null;
        public static string GetResetAutoIncrease(DBManager Manager, string Table) => Manager.GetResetAutoIncrease(Table);

        public abstract void Dispose();
    }
}
