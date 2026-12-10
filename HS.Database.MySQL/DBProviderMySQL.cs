using HS.Database.Connection;
using System.Collections.Generic;
#if NET20
using DBParamMap = System.Collections.Generic.IDictionary<string, string>;
#else
using DBParamMap = System.Collections.Generic.IReadOnlyDictionary<string, string>;
#endif

namespace HS.Database
{
    /// <summary>MySQL 를 <see cref="DBProvider.Get"/> 으로 고를 수 있게 등록한다.</summary>
    public sealed class DBProviderMySQL : DBProvider
    {
        public override string Kind => DBConnectionMySQL.KIND;
        public override int DefaultPort => DBConnectionMySQL.PORT;
        public override DBDialect Dialect => DBDialectMySQL.Instance;
        public override string[] Aliases => new[] { "MariaDB" };
        public override DBConnection Create(string Server, string ID, string PW, string DB, int Timeout, DBParamMap Param = null) => DBConnectionMySQL.Create(Server, ID, PW, DB, Timeout, Param);

        public override DBConnection Create(string ConnectionString) => DBConnectionMySQL.FromConnectionString(ConnectionString);

        public static void Register() => Register(new DBProviderMySQL());
    }
}
