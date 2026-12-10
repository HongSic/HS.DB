using MySql.Data.MySqlClient;
using System;
using System.Data.Common;

namespace HS.DB.Param
{
    public class DBParamMySQL : DBParam
    {
        readonly MySqlDbType? type;
        public DBParamMySQL(string Name, object Value) : base(Name, Value) { }
        public DBParamMySQL(string Name, object Value, MySqlDbType Type) : base(Name, Value) { type = Type; }

        public MySqlDbType Type { get { return type ?? Create().MySqlDbType; } }

        MySqlParameter Create()
        {
            var param = new MySqlParameter { ParameterName = Key, Value = Value ?? DBNull.Value };
            if (type != null) param.MySqlDbType = type.Value;
            return param;
        }
        public override DbParameter ToParameter(DbCommand Command) => Create();

        public static explicit operator MySqlParameter(DBParamMySQL Param) { return Param.Create(); }
    }
}
