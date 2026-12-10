using HS.DB.Command;
using HS.DB.Result;
using System;
#if !NET20
using System.Threading.Tasks;
#endif
using HS.DB.Manager;
using System.Data.Common;
using System.Data;
using HS.Utils;

namespace HS.DB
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

        public abstract DBCommand Prepare(string SQLQuery);

        public abstract void StartTransaction();
        public abstract void StartTransaction(IsolationLevel isolation);
        public abstract void CommitTransaction();
        public abstract void RollbackTransaction();
        public abstract DbTransaction Transaction { get; }

        public virtual bool IsTransactionMode => Transaction != null;

        #region ExcuteArea
        #region Excute
        public virtual DBResult Excute(string command) { return Excute(command, null); }
        public abstract DBResult Excute(string SQLQuery, params DBParam[] param);
        #endregion

        #region ExcuteAsync
#if !NET20
        public virtual async Task<DBResult> ExcuteAsync(string command) { return await ExcuteAsync(command, null); }
        public abstract Task<DBResult> ExcuteAsync(string SQLQuery, params DBParam[] param);
#endif
        #endregion

        #region ExcuteNonQuery
        public virtual int ExcuteNonQuery(string command) { return ExcuteNonQuery(command, null); }
        public abstract int ExcuteNonQuery(string SQLQuery, params DBParam[] param);
        #endregion

        #region ExcuteNonQueryAsync
#if !NET20
        public virtual async Task<int> ExcuteNonQueryAsync(string command) { return await ExcuteNonQueryAsync(command, null); }
        public abstract Task<int> ExcuteNonQueryAsync(string SQLQuery, params DBParam[] param);
#endif
        #endregion

        #region ExcuteOnce
        public virtual object ExcuteOnce(string command) { return ExcuteOnce(command, null); }
        public abstract object ExcuteOnce(string SQLQuery, params DBParam[] param);
        #endregion

        #region ExcuteOnceAsync
#if !NET20
        public virtual async Task<object> ExcuteOnceAsync(string command) { return await ExcuteOnceAsync(command, null); }
        public abstract Task<object> ExcuteOnceAsync(string SQLQuery, params DBParam[] param);
#endif
        #endregion
        #endregion

        #region GetJSON
        public virtual string GetJSON(string command, bool Bracket = true) { return GetJSON(command, Bracket, null); }
        public abstract string GetJSON(string SQLQuery, bool Bracket = true, params DBParam[] param);
        #endregion

        /// <summary>
        /// DBMS 별 LastInsertQuery 반환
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
