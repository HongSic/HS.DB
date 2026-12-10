using System;
using System.Data.Common;

namespace HS.Database
{
    public abstract class DBParam
    {
        public DBParam(string Key, object Value) { this.Key = Key; this.Value = Value;}
        public virtual string Key { get; private set; }
        public virtual object Value { get; private set; }

        /// <summary>
        /// 이 매개변수를 드라이버의 매개변수로 만든다 (부를 때마다 새로 — 한 매개변수를 여러 명령에 쓸 수 있게).
        /// 기본 구현은 드라이버를 가리지 않는다. null 값은 DBNull 로 보낸다.
        /// </summary>
        public virtual DbParameter ToParameter(DbCommand Command)
        {
            var param = Command.CreateParameter();
            param.ParameterName = Key;
            param.Value = Value ?? DBNull.Value;
            return param;
        }
    }
}
