using HS.Database.Connection;
using DBParamMap = System.Collections.Generic.IReadOnlyDictionary<string, string>;

namespace HS.Database
{
    /// <summary>PostgreSQL 를 <see cref="DBProvider.Get"/> 으로 고를 수 있게 등록한다.</summary>
    public sealed class DBProviderPostgreSQL : DBProvider
    {
        public override string Kind => DBConnectionPostgreSQL.KIND;
        public override int DefaultPort => DBConnectionPostgreSQL.PORT;
        public override DBDialect Dialect => DBDialectPostgreSQL.Instance;
        public override string[] Aliases => new[] { "Postgres", "Npgsql" };
        public override DBConnection Create(string Server, string ID, string PW, string DB, int Timeout, DBParamMap Param = null) => DBConnectionPostgreSQL.Create(Server, ID, PW, DB, Timeout, Param);

        public override DBConnection Create(string ConnectionString) => DBConnectionPostgreSQL.FromConnectionString(ConnectionString);

        public static void Register() => Register(new DBProviderPostgreSQL());
    }
}
