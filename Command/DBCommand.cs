using HS.DB.Result;
using System;
using System.Data;
#if !NET20
using System.Threading.Tasks;
#endif

namespace HS.DB.Command
{
    public abstract class DBCommand : IDisposable
    {
        public abstract string SQLQuery { get; }
        public abstract CommandType CommandType { get; set; }

        public abstract DBCommand Add(DBParam Param);
        public abstract DBCommand Add(object Value);
        public abstract DBCommand Add(string Key, object Value);

        public virtual DBCommand AddRange(params DBParam[] Params)
        {
            for (int i = 0; Params != null && i < Params.Length; i++) Add(Params[i]);
            return this;
        }

        public abstract DBResult Excute();
#if !NET20
        public abstract Task<DBResult> ExcuteAsync();
#endif


        public abstract int ExcuteNonQuery();
#if !NET20
        public abstract Task<int> ExcuteNonQueryAsync();
#endif


        public abstract object ExcuteOnce();
#if !NET20
        public abstract Task<object> ExcuteOnceAsync();
#endif

        public abstract void Dispose();
    }
}
