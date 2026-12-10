using HS.Database.Connection;

namespace HS.Database.Manager
{
    public class DBManagerPostgreSQL : DBManagerSQL
    {
        public override DBDialect Dialect => DBDialectPostgreSQL.Instance;

        internal DBManagerPostgreSQL(DBConnectionPostgreSQL Connector) : base(Connector) { }



    }
}
