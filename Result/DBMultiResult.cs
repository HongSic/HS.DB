using System;
using System.Collections.Generic;

namespace HS.Database.Result
{
    /// <summary>
    /// 명령 하나의 여러 결과 묶음을 차례로 읽는다 (Dapper 의 QueryMultiple) — <see cref="DBManager.QueryMultiple"/>.
    /// <code>
    /// using (var multi = db.QueryMultiple("SELECT * FROM users WHERE id = @id; SELECT * FROM orders WHERE user_id = @id", new { id = 7 }))
    /// {
    ///     User user = multi.ReadFirst&lt;User&gt;();
    ///     List&lt;Order&gt; orders = multi.Read&lt;Order&gt;();
    /// }
    /// </code>
    /// 읽을 때마다 다음 묶음으로 넘어간다. Oracle 은 명령 하나에 SELECT 를 여럿 넣을 수 없다 (묶음이 하나뿐).
    /// </summary>
    public sealed class DBMultiResult : IDisposable
    {
        readonly DBResult Result;
        bool Started;

        public DBMultiResult(DBResult Result)
        {
            if (Result == null) throw new ArgumentNullException(nameof(Result));
            this.Result = Result;
        }

        /// <summary>묶음을 다 읽었는지.</summary>
        public bool IsConsumed { get; private set; }

        /// <summary>읽을 묶음으로 (첫 번째는 그대로, 그 뒤는 다음 것으로).</summary>
        void Next()
        {
            if (IsConsumed) throw new InvalidOperationException("결과 묶음을 이미 다 읽었습니다.");
            if (!Started) { Started = true; return; }
            if (!Result.NextResult()) { IsConsumed = true; throw new InvalidOperationException("결과 묶음이 더 없습니다."); }
        }

        /// <summary>지금 묶음을 T 의 목록으로 (<see cref="DBMap"/>).</summary>
        public List<T> Read<T>()
        {
            Next();
            var list = new List<T>();
            DBRowMapper<T> map = null;
            while (Result.MoveNext()) { if (map == null) map = DBMap.For<T>(Result); list.Add(map(Result)); }
            return list;
        }
        /// <summary>지금 묶음의 첫 줄 (없으면 T 의 기본값).</summary>
        public T ReadFirst<T>()
        {
            Next();
            return Result.MoveNext() ? DBMap.For<T>(Result)(Result) : default(T);
        }
        /// <summary>지금 묶음이 꼭 한 줄이어야 한다 (아니면 InvalidOperationException).</summary>
        public T ReadSingle<T>()
        {
            Next();
            if (!Result.MoveNext()) throw new InvalidOperationException("결과가 없습니다 (한 줄이어야 함).");
            T value = DBMap.For<T>(Result)(Result);
            if (Result.MoveNext()) throw new InvalidOperationException("결과가 한 줄보다 많습니다.");
            return value;
        }

        public void Dispose() { IsConsumed = true; Result.Dispose(); }
    }
}
