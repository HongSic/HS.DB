using HS.Database.Result;
using System;
using System.Data;
#if !NET20
using System.Threading;
using System.Threading.Tasks;
#endif

namespace HS.Database.Command
{
    public abstract class DBCommand : IDisposable
    {
        public abstract string SQLQuery { get; }
        public abstract CommandType CommandType { get; set; }
        /// <summary>이 명령이 기다리는 시간 (초). 0 은 끝없이.</summary>
        public virtual int CommandTimeout { get { throw new NotSupportedException(); } set { throw new NotSupportedException(); } }
        /// <summary>실행 중인 명령을 끊는다 (다른 스레드에서 부른다).</summary>
        public virtual void Cancel() { throw new NotSupportedException(); }

        public abstract DBCommand Add(DBParam Param);
        public abstract DBCommand Add(object Value);
        public abstract DBCommand Add(string Key, object Value);

        public virtual DBCommand AddRange(params DBParam[] Params)
        {
            for (int i = 0; Params != null && i < Params.Length; i++) Add(Params[i]);
            return this;
        }

        public abstract DBResult Execute();
#if !NET20
        public abstract Task<DBResult> ExecuteAsync();
#endif


        public abstract int ExecuteNonQuery();
#if !NET20
        public abstract Task<int> ExecuteNonQueryAsync();
#endif


        public abstract object ExecuteOnce();
#if !NET20
        public abstract Task<object> ExecuteOnceAsync();
#endif

#if !NET20
        public virtual Task<DBResult> ExecuteAsync(CancellationToken Cancel) { Cancel.ThrowIfCancellationRequested(); return ExecuteAsync(); }
        public virtual Task<int> ExecuteNonQueryAsync(CancellationToken Cancel) { Cancel.ThrowIfCancellationRequested(); return ExecuteNonQueryAsync(); }
        public virtual Task<object> ExecuteOnceAsync(CancellationToken Cancel) { Cancel.ThrowIfCancellationRequested(); return ExecuteOnceAsync(); }
#endif

        public abstract void Dispose();
    }
}
