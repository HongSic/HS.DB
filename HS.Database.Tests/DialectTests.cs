using HS.Database;
using HS.Database.Connection;
using HS.Database.Manager;
using HS.Utils;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using Xunit;

namespace HS.Database.Tests
{
    /// <summary>서버 없이 확인하는 것: 값 → SQL 글자, 방언, 종류 찾기, 연결 문자열.</summary>
    public class DialectTests
    {
        static DBManager Manager(string Kind) => ((DBConnectionSQL)DBProvider.Get(Kind).Create("host1", "user1", "pw1", "db1", 5, new Dictionary<string, string> { { "Port", "12345" } })).Manager;

        [Fact]
        public void 날짜는_24시간제()
        {
            Assert.Equal("'2026-03-04 15:06:07.089'", DBUtils.GetDBString(new DateTime(2026, 3, 4, 15, 6, 7, 89)));
        }

        [Fact]
        public void 시간_간격()
        {
            Assert.Equal("'01:02:03.004'", DBUtils.GetDBString(new TimeSpan(0, 1, 2, 3, 4)));
            Assert.Equal("'25:00:00.000'", DBUtils.GetDBString(TimeSpan.FromHours(25)));
            Assert.Equal("'-00:30:00.000'", DBUtils.GetDBString(TimeSpan.FromMinutes(-30)));
        }

        [Fact]
        public void 글자의_따옴표는_두_번()
        {
            Assert.Equal("'O''Brien'", DBUtils.GetDBString("O'Brien"));
            Assert.Equal("''' OR 1=1 --'", DBUtils.GetDBString("' OR 1=1 --"));
            Assert.Equal("null", DBUtils.GetDBString(null));
            Assert.Equal("null", DBUtils.GetDBString(DBNull.Value));
        }

        [Fact]
        public void 수는_문화권과_무관()
        {
            var old = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo("de-DE");   // 소수점이 쉼표인 문화권
                Assert.Equal("1.5", DBUtils.GetDBString(1.5m));
                Assert.Equal("-2.25", DBUtils.GetDBString(-2.25));
                Assert.Equal("7", DBUtils.GetDBString(7L));
            }
            finally { Thread.CurrentThread.CurrentCulture = old; }
        }

        [Fact]
        public void 참거짓과_바이트()
        {
            Assert.Equal("1", DBUtils.GetDBString(true));
            Assert.Equal("0", DBUtils.GetDBString(false));
            Assert.Equal("0x0AFF", DBUtils.GetDBString(new byte[] { 10, 255 }));
            Assert.Equal("0x0AFF", DBUtils.GetDBString(new List<byte> { 10, 255 }));
        }

        [Fact]
        public void MySQL_은_역슬래시도_막는다()
        {
            var m = Manager("MySQL");
            Assert.Equal(@"'a\\'' OR 1=1 -- '", m.GetDBValue(@"a\' OR 1=1 -- "));
            Assert.Equal("`col`", m.GetQuote("col"));
            Assert.Equal("SELECT 1 LIMIT 20, 10", m.ApplyLimitBuild("SELECT 1", 20, 10));
            Assert.Equal('@', m.StatementPrefix);
        }

        [Fact]
        public void MSSQL_방언()
        {
            var m = Manager("MSSQL");
            Assert.Equal("[col]", m.GetQuote("col"));
            Assert.Equal("SELECT 1 ORDER BY a OFFSET 20 ROWS FETCH NEXT 10 ROWS ONLY", m.ApplyLimitBuild("SELECT 1 ORDER BY a", 20, 10));
            Assert.Equal("SELECT SCOPE_IDENTITY()", m.LastInsertSQL);
        }

        [Fact]
        public void PostgreSQL_방언()
        {
            var m = Manager("PostgreSQL");
            Assert.Equal("TRUE", m.GetDBValue(true));
            Assert.Equal(@"'\x0AFF'::bytea", m.GetDBValue(new byte[] { 10, 255 }));
            Assert.Equal("\"col\"", m.GetQuote("col"));
            Assert.Equal("SELECT 1 LIMIT 10 OFFSET 20", m.ApplyLimitBuild("SELECT 1", 20, 10));
        }

        [Fact]
        public void Oracle_방언()
        {
            var m = (DBManagerOracle)Manager("Oracle");
            Assert.Equal(':', m.StatementPrefix);
            Assert.Equal("TIMESTAMP '2026-03-04 15:06:07.000'", m.GetDBValue(new DateTime(2026, 3, 4, 15, 6, 7)));
            Assert.Equal("HEXTORAW('0AFF')", m.GetDBValue(new byte[] { 10, 255 }));
            Assert.Null(m.LastInsertSQL);
            Assert.Throws<NotSupportedException>(() => m.GetLastInsert("t"));
            Assert.Throws<NotSupportedException>(() => DBProvider.Get("Oracle").Dialect.GetLastInsert("t"));
            Assert.True(m.BindByName);   // 기본: 이름으로 묶기
            Assert.Throws<NotSupportedException>(() => m.ExecuteInsert("INSERT INTO t VALUES (1)"));
            Assert.Contains("rnum > 20", m.ApplyLimitBuild("SELECT 1 FROM DUAL", 20, 10));
            Assert.DoesNotContain(";", m.ApplyLimitBuild("SELECT 1 FROM DUAL", 20, 10));
        }

        [Fact]
        public void 방언은_연결_없이()
        {
            Assert.Equal("[a]", DBProvider.Get("MSSQL").Dialect.GetQuote("a"));
            Assert.Equal("`a`", DBProvider.Get("MariaDB").Dialect.GetQuote("a"));
            Assert.Equal("SELECT lastval()", DBProvider.Get("PostgreSQL").Dialect.LastInsertSQL);
            Assert.Equal("MSSQL", Manager("MSSQL").Kind);
        }

        [Fact]
        public void Oracle_명령_설정()
        {
            var m = (DBManagerOracle)Manager("Oracle");
            m.InitialLOBFetchSize = -1; m.CommandTimeout = 9;
            using (var cmd = (Oracle.ManagedDataAccess.Client.OracleCommand)m.CreateCommand("SELECT :a FROM DUAL", new HS.Database.Param.DBParamSQL(":a", 1)))
            {
                Assert.True(cmd.BindByName);
                Assert.Equal(-1, cmd.InitialLOBFetchSize);
                Assert.Equal(9, cmd.CommandTimeout);
                Assert.Single(cmd.Parameters);
            }
        }

        [Theory]
        [InlineData("MSSQL", "MSSQL")]
        [InlineData("mssql", "MSSQL")]
        [InlineData("MySQL", "MySQL")]
        [InlineData("MariaDB", "MySQL")]
        [InlineData("PostgreSQL", "PostgreSQL")]
        [InlineData("postgres", "PostgreSQL")]
        [InlineData("Oracle", "Oracle")]
        [InlineData("SQLite", "SQLite")]
        public void 종류_이름으로_찾기(string Name, string Kind)
        {
            var provider = DBProvider.Get(Name);
            Assert.NotNull(provider);
            Assert.Equal(Kind, provider.Kind);
        }

        [Theory]
        [InlineData("MSSQL", "Data Source=h\\inst;Initial Catalog=d;User ID=u;Password=p;Encrypt=False", "h\\inst")]
        [InlineData("MySQL", "Server=h;Port=3307;User ID=u;Password=p;Database=d", "h")]
        [InlineData("PostgreSQL", "Host=h;Port=5433;Username=u;Password=p;Database=d", "h")]
        [InlineData("Oracle", "Data Source=h:1522/svc;User Id=u;Password=p", "h:1522/svc")]
        [InlineData("SQLite", "Data Source=x.db;Mode=ReadWrite", "x.db")]
        public void 연결_문자열을_그대로(string Kind, string ConnectionString, string Server)
        {
            var conn = (DBConnectionSQL)DBProvider.Get(Kind).Create(ConnectionString);
            Assert.Equal(ConnectionString, conn.ConnectionString);
            Assert.Equal(Server, conn.Server);
            Assert.Equal(DBStatus.Closed, conn.Status);
            Assert.Equal(Kind, conn.Manager.Kind);
            var factory = new DBFactory(DBProvider.Get(Kind), ConnectionString);
            Assert.Equal(ConnectionString, factory.CreateConnection().ConnectionString);
        }

        [Fact]
        public void 없는_종류는_null() { Assert.Null(DBProvider.Get("NoSuchDB")); Assert.Null(DBProvider.Get(null)); }

        [Theory]
        [InlineData("MSSQL")]
        [InlineData("MySQL")]
        [InlineData("PostgreSQL")]
        [InlineData("Oracle")]
        public void 연결_문자열에_포트(string Kind)
        {
            var conn = DBProvider.Get(Kind).Create("host1", "user1", "pw1", "db1", 5, new Dictionary<string, string> { { "Port", "12345" } });
            Assert.Contains("12345", conn.ConnectionString);
            Assert.Contains("host1", conn.ConnectionString);
            Assert.Equal(DBStatus.Closed, conn.Status);
        }
    }
}
