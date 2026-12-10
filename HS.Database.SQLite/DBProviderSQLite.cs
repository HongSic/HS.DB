using HS.Database.Connection;
using DBParamMap = System.Collections.Generic.IReadOnlyDictionary<string, string>;

namespace HS.Database
{
    /// <summary>SQLite 를 <see cref="DBProvider.Get"/> 으로 고를 수 있게 등록한다.</summary>
    public sealed class DBProviderSQLite : DBProvider
    {
        public override string Kind => DBConnectionSQLite.KIND;
        public override int DefaultPort => DBConnectionSQLite.PORT;
        public override DBDialect Dialect => DBDialectSQLite.Instance;
        public override DBConnection Create(string Server, string ID, string PW, string DB, int Timeout, DBParamMap Param = null) => DBConnectionSQLite.Create(Server, ID, PW, DB, Timeout, Param);

        public override DBConnection Create(string ConnectionString) => DBConnectionSQLite.FromConnectionString(ConnectionString);

        public static void Register() => Register(new DBProviderSQLite());
    }
}
