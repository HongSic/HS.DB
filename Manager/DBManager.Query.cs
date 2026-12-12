using HS.Database.Result;
using System;
using System.Collections.Generic;
#if !NET20
using System.Threading;
using System.Threading.Tasks;
#endif

namespace HS.Database
{
    // 객체로 매개변수 주기 + 줄을 객체로 읽기 (Dapper 식), ADO.NET 과 같은 이름 (ExecuteScalar / ExecuteReader).
    // 모두 기존 Execute / ExecuteNonQuery / ExecuteOnce 를 거치므로 트랜잭션, 시간 제한, DB 별 우회 (Oracle 10g LOB 등) 가 그대로 적용된다.
    public abstract partial class DBManager
    {
        /// <summary>SQL 과 매개변수 객체를 이 DB 에 맞게 묶는다 (<see cref="DBBinder"/>).</summary>
        public virtual DBBound Bind(string SQLQuery, object Param) => DBBinder.Bind(Dialect, SQLQuery, Param);

        #region 객체 매개변수 (new { 이름 = 값 })
        /// <summary>질의 실행. Param 은 익명 형식 / 객체 / IDictionary / DBParam (<see cref="DBBinder"/>).</summary>
        public virtual DBResult Execute(string SQLQuery, object Param) { var b = Bind(SQLQuery, Param); return Execute(b.SQL, b.Params); }
        public virtual int ExecuteNonQuery(string SQLQuery, object Param) { var b = Bind(SQLQuery, Param); return ExecuteNonQuery(b.SQL, b.Params); }
        public virtual object ExecuteOnce(string SQLQuery, object Param) { var b = Bind(SQLQuery, Param); return ExecuteOnce(b.SQL, b.Params); }
        public virtual T ExecuteOnce<T>(string SQLQuery, object Param) => DBResult.ConvertTo<T>(ExecuteOnce(SQLQuery, Param));
        /// <summary>INSERT 하고 새 행 번호를 돌려준다 (<see cref="ExecuteInsert(string, DBParam[])"/>).</summary>
        public virtual object ExecuteInsert(string SQLQuery, object Param) { var b = Bind(SQLQuery, Param); return ExecuteInsert(b.SQL, b.Params); }
        public virtual object ExecuteInsertKey(string SQLQuery, string KeyColumn, object Param) { var b = Bind(SQLQuery, Param); return ExecuteInsertKey(b.SQL, KeyColumn, b.Params); }
        #endregion

        #region ADO.NET 과 같은 이름
        /// <summary>첫 줄 첫 칸 (<see cref="ExecuteOnce(string, DBParam[])"/> 와 같다 — DbCommand.ExecuteScalar).</summary>
        public object ExecuteScalar(string SQLQuery) => ExecuteOnce(SQLQuery);
        public object ExecuteScalar(string SQLQuery, params DBParam[] param) => ExecuteOnce(SQLQuery, param);
        public object ExecuteScalar(string SQLQuery, object Param) => ExecuteOnce(SQLQuery, Param);
        /// <summary>첫 줄 첫 칸을 T 로 (NULL 이거나 줄이 없으면 T 의 기본값).</summary>
        public T ExecuteScalar<T>(string SQLQuery) => ExecuteOnce<T>(SQLQuery, (DBParam[])null);
        public T ExecuteScalar<T>(string SQLQuery, params DBParam[] param) => ExecuteOnce<T>(SQLQuery, param);
        public T ExecuteScalar<T>(string SQLQuery, object Param) => ExecuteOnce<T>(SQLQuery, Param);
        /// <summary>결과를 한 줄씩 읽기 (<see cref="Execute(string, DBParam[])"/> 와 같다 — DbCommand.ExecuteReader).</summary>
        public DBResult ExecuteReader(string SQLQuery) => Execute(SQLQuery);
        public DBResult ExecuteReader(string SQLQuery, params DBParam[] param) => Execute(SQLQuery, param);
        public DBResult ExecuteReader(string SQLQuery, object Param) => Execute(SQLQuery, Param);
        #endregion

        #region 줄 → 객체 (DBMap)
        /// <summary>
        /// 질의 결과를 T 의 목록으로 (<see cref="DBMap"/>: 열 이름과 같은 속성에 넣음, 값 하나짜리 형식은 첫 칸).
        /// <code>List&lt;User&gt; users = db.Query&lt;User&gt;("SELECT id, user_name FROM users WHERE age &gt;= @age", new { age = 20 });</code>
        /// </summary>
        public virtual List<T> Query<T>(string SQLQuery, object Param = null)
        {
            var list = new List<T>();
            using (var result = Execute(SQLQuery, Param))
            {
                DBRowMapper<T> map = null;
                while (result.MoveNext()) { if (map == null) map = DBMap.For<T>(result); list.Add(map(result)); }
            }
            return list;
        }
        /// <summary>목록으로 모으지 않고 읽는 대로 하나씩 (큰 결과용). 끝까지 돌거나 foreach 를 나가면 결과가 닫힌다 — 그 전에는 같은 연결로 다른 질의를 못 하는 DB 가 있다.</summary>
        public virtual IEnumerable<T> QueryLazy<T>(string SQLQuery, object Param = null)
        {
            using (var result = Execute(SQLQuery, Param))
            {
                DBRowMapper<T> map = null;
                while (result.MoveNext()) { if (map == null) map = DBMap.For<T>(result); yield return map(result); }
            }
        }
        /// <summary>첫 줄만 (없으면 T 의 기본값 — Dapper 의 QueryFirstOrDefault).</summary>
        public virtual T QueryFirst<T>(string SQLQuery, object Param = null)
        {
            using (var result = Execute(SQLQuery, Param)) return result.MoveNext() ? DBMap.For<T>(result)(result) : default(T);
        }
        /// <summary><see cref="QueryFirst{T}(string, object)"/> 와 같다 (Dapper 와 같은 이름).</summary>
        public T QueryFirstOrDefault<T>(string SQLQuery, object Param = null) => QueryFirst<T>(SQLQuery, Param);
        /// <summary>꼭 한 줄이어야 한다 (없거나 둘 이상이면 InvalidOperationException).</summary>
        public virtual T QuerySingle<T>(string SQLQuery, object Param = null) => Single<T>(SQLQuery, Param, true);
        /// <summary>한 줄이거나 없어야 한다 (없으면 T 의 기본값, 둘 이상이면 InvalidOperationException).</summary>
        public virtual T QuerySingleOrDefault<T>(string SQLQuery, object Param = null) => Single<T>(SQLQuery, Param, false);
        T Single<T>(string SQLQuery, object Param, bool Must)
        {
            using (var result = Execute(SQLQuery, Param))
            {
                if (!result.MoveNext())
                {
                    if (Must) throw new InvalidOperationException("결과가 없습니다 (한 줄이어야 함).");
                    return default(T);
                }
                T value = DBMap.For<T>(result)(result);
                if (result.MoveNext()) throw new InvalidOperationException("결과가 한 줄보다 많습니다.");
                return value;
            }
        }
        #endregion

#if !NET20
        #region 비동기
        public virtual Task<DBResult> ExecuteAsync(string SQLQuery, object Param, CancellationToken Cancel = default(CancellationToken)) { var b = Bind(SQLQuery, Param); return ExecuteAsync(b.SQL, Cancel, b.Params); }
        public virtual Task<int> ExecuteNonQueryAsync(string SQLQuery, object Param, CancellationToken Cancel = default(CancellationToken)) { var b = Bind(SQLQuery, Param); return ExecuteNonQueryAsync(b.SQL, Cancel, b.Params); }
        public virtual Task<object> ExecuteOnceAsync(string SQLQuery, object Param, CancellationToken Cancel = default(CancellationToken)) { var b = Bind(SQLQuery, Param); return ExecuteOnceAsync(b.SQL, Cancel, b.Params); }
        public virtual async Task<T> ExecuteOnceAsync<T>(string SQLQuery, object Param, CancellationToken Cancel = default(CancellationToken)) => DBResult.ConvertTo<T>(await ExecuteOnceAsync(SQLQuery, Param, Cancel).ConfigureAwait(false));
        public virtual Task<object> ExecuteInsertAsync(string SQLQuery, object Param, CancellationToken Cancel = default(CancellationToken)) { var b = Bind(SQLQuery, Param); return ExecuteInsertAsync(b.SQL, Cancel, b.Params); }
        public Task<object> ExecuteScalarAsync(string SQLQuery, object Param = null, CancellationToken Cancel = default(CancellationToken)) => ExecuteOnceAsync(SQLQuery, Param, Cancel);
        public Task<T> ExecuteScalarAsync<T>(string SQLQuery, object Param = null, CancellationToken Cancel = default(CancellationToken)) => ExecuteOnceAsync<T>(SQLQuery, Param, Cancel);

        public virtual async Task<List<T>> QueryAsync<T>(string SQLQuery, object Param = null, CancellationToken Cancel = default(CancellationToken))
        {
            var list = new List<T>();
            using (var result = await ExecuteAsync(SQLQuery, Param, Cancel).ConfigureAwait(false))
            {
                DBRowMapper<T> map = null;
                while (result.MoveNext()) { if (map == null) map = DBMap.For<T>(result); list.Add(map(result)); }
            }
            return list;
        }
        public virtual async Task<T> QueryFirstAsync<T>(string SQLQuery, object Param = null, CancellationToken Cancel = default(CancellationToken))
        {
            using (var result = await ExecuteAsync(SQLQuery, Param, Cancel).ConfigureAwait(false)) return result.MoveNext() ? DBMap.For<T>(result)(result) : default(T);
        }
        public Task<T> QueryFirstOrDefaultAsync<T>(string SQLQuery, object Param = null, CancellationToken Cancel = default(CancellationToken)) => QueryFirstAsync<T>(SQLQuery, Param, Cancel);
        #endregion
#endif
    }
}
