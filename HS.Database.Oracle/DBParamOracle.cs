using Oracle.ManagedDataAccess.Client;
using System;
using System.Data.Common;

namespace HS.Database.Param
{
    public class DBParamOracle : DBParam
    {
        readonly OracleDbType? type;
        public DBParamOracle(string Name, object Value) : base(Name, Value) { }
        public DBParamOracle(string Name, object Value, OracleDbType Type) : base(Name, Value) { type = Type; }

        public OracleDbType Type { get { return type ?? Create().OracleDbType; } }

        OracleParameter Create()
        {
            var param = new OracleParameter { ParameterName = Key, Value = Value ?? DBNull.Value };
            if (type != null) param.OracleDbType = type.Value;
            return param;
        }
        public override DbParameter ToParameter(DbCommand Command) => Create();

        public static explicit operator OracleParameter(DBParamOracle Param) { return Param.Create(); }
    }
}
