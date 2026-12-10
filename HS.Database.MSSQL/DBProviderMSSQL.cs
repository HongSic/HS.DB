using HS.Database.Connection;
using System.Collections.Generic;
#if NET20
using DBParamMap = System.Collections.Generic.IDictionary<string, string>;
#else
using DBParamMap = System.Collections.Generic.IReadOnlyDictionary<string, string>;
#endif

namespace HS.Database
{
    /// <summary>MSSQL 를 <see cref="DBProvider.Get"/> 으로 고를 수 있게 등록한다.</summary>
    public sealed class DBProviderMSSQL : DBProvider
    {
        public override string Kind => DBConnectionMSSQL.KIND;
        public override int DefaultPort => DBConnectionMSSQL.PORT;
        public override DBDialect Dialect => DBDialectMSSQL.Instance;
        public override DBConnection Create(string Server, string ID, string PW, string DB, int Timeout, DBParamMap Param = null) => DBConnectionMSSQL.Create(Server, ID, PW, DB, Timeout, Param);

        public override DBConnection Create(string ConnectionString) => DBConnectionMSSQL.FromConnectionString(ConnectionString);

        public static void Register() => Register(new DBProviderMSSQL());
    }
}
