#if MSSQL_MICROSOFT
using Microsoft.Data.SqlClient;
#else
using System.Data.SqlClient;
#endif
using System;
using System.Data;
using System.Data.Common;

namespace HS.Database.Param
{
    public class DBParamMSSQL : DBParam
    {
        readonly SqlDbType? type;
        public DBParamMSSQL(string Name, object Value) : base(Name, Value) { }
        public DBParamMSSQL(string Name, object Value, SqlDbType Type) : base(Name, Value) { type = Type; }
        public SqlDbType Type { get { return type ?? Create().SqlDbType; } }

        SqlParameter Create()
        {
            var param = new SqlParameter { ParameterName = Key, Value = Value ?? DBNull.Value };
            if (type != null) param.SqlDbType = type.Value;
            return param;
        }
        public override DbParameter ToParameter(DbCommand Command) => Create();

        public static explicit operator SqlParameter(DBParamMSSQL Param) { return Param.Create(); }
    }
}
