using HS.Database;
using HS.Database.Connection;
using HS.Database.Manager;
using HS.Database.Param;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Xunit;

namespace HS.Database.Tests
{
    public class SqliteTests : IDisposable
    {
        readonly string path = Path.Combine(Path.GetTempPath(), "hsdb_" + Guid.NewGuid().ToString("N") + ".db");
        public void Dispose()
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            try { File.Delete(path); } catch { }
        }

        [Fact]
        public async Task 공통_동작()
        {
            using (var m = DBProvider.Get("SQLite").Connect(path, null, null, null, 5)) await DbScenario.Run(m);
        }

        [Fact]
        public async Task 메모리_DB_와_비동기_열기()
        {
            using (var m = await DBConnectionSQLite.ConnectAsync(":memory:"))
            {
                Assert.Equal(DBStatus.Opened, m.Connector.Status);
                Assert.Equal(3L, (long)m.ExecuteOnce("SELECT 1 + @a", new DBParamSQL("@a", 2)));
                Assert.False(string.IsNullOrEmpty(m.Connector.ServerVersion));
            }
        }

        [Fact]
        public void 사용자_함수()
        {
            using (var m = DBConnectionSQLite.Connect(":memory:"))
            {
                m.SqliteConnector.CreateFunction("twice", (long x) => x * 2);
                Assert.Equal(42L, (long)m.ExecuteOnce("SELECT twice(21)"));
            }
        }

        [Fact]
        public void 자동_증가_되돌리기()
        {
            using (var m = DBConnectionSQLite.Connect(path))
            {
                m.ExecuteNonQuery("CREATE TABLE a (id INTEGER PRIMARY KEY AUTOINCREMENT, v TEXT)");
                Assert.Equal(1L, (long)m.ExecuteInsert("INSERT INTO a (v) VALUES ('x')"));
                Assert.Equal(2L, (long)m.ExecuteInsert("INSERT INTO a (v) VALUES ('y')"));
                m.ExecuteNonQuery("DELETE FROM a");
                m.ExecuteNonQuery(m.GetResetAutoIncrease("a"));
                Assert.Equal(1L, (long)m.ExecuteInsert("INSERT INTO a (v) VALUES ('z')"));
            }
        }

        [Fact]
        public void 닫으면_트랜잭션은_버려진다()
        {
            using (var m = DBConnectionSQLite.Connect(path))
            {
                m.ExecuteNonQuery("CREATE TABLE b (v INTEGER)");
                m.BeginTransaction();
                m.ExecuteNonQuery("INSERT INTO b VALUES (1)");
            }
            using (var m = DBConnectionSQLite.Connect(path)) Assert.Equal(0L, (long)m.ExecuteOnce("SELECT COUNT(*) FROM b"));
        }
    }

    public class FactoryTests : IDisposable
    {
        readonly string path = Path.Combine(Path.GetTempPath(), "hsdb_" + Guid.NewGuid().ToString("N") + ".db");
        public void Dispose()
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            try { File.Delete(path); } catch { }
        }

        [Fact]
        public async Task 여러_작업이_공장_하나를_같이_쓴다()
        {
            var factory = DBFactory.Create("SQLite", path, null, null, null, 30);
            factory.CommandTimeout = 13;
            Assert.Equal("SQLite", factory.Kind);
            Assert.Equal("\"a\"", factory.Dialect.GetQuote("a"));
            Assert.True(factory.TryOpen(out var error)); Assert.Null(error);

            using (var m = factory.Open())
            {
                Assert.Equal(13, m.CommandTimeout);
                m.ExecuteNonQuery("PRAGMA journal_mode = WAL");
                m.ExecuteNonQuery("CREATE TABLE c (id INTEGER PRIMARY KEY AUTOINCREMENT, worker INTEGER)");
            }

            var tasks = new List<Task>();
            for (int w = 0; w < 8; w++)
            {
                int worker = w;
                tasks.Add(Task.Run(async () =>
                {
                    for (int i = 0; i < 25; i++)
                        using (var m = await factory.OpenAsync())
                        using (var tx = m.BeginTransaction())
                        {
                            await m.ExecuteNonQueryAsync("INSERT INTO c (worker) VALUES (@w)", new DBParamSQL("@w", worker));
                            tx.Commit();
                        }
                }));
            }
            await Task.WhenAll(tasks);

            using (var m = factory.Open())
            {
                Assert.Equal(200L, m.ExecuteOnce<long>("SELECT COUNT(*) FROM c"));
                Assert.Equal(8L, m.ExecuteOnce<long>("SELECT COUNT(DISTINCT worker) FROM c"));
            }
        }

        [Fact]
        public void 없는_종류는_예외() { Assert.Throws<NotSupportedException>(() => DBFactory.Create("NoSuchDB", "x", null, null, null)); }

        [Fact]
        public async Task 열기_취소()
        {
            var factory = DBFactory.Create("SQLite", path, null, null, null);
            using (var cts = new System.Threading.CancellationTokenSource())
            {
                cts.Cancel();
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() => factory.OpenAsync(cts.Token));
            }
        }
    }

    /// <summary>실제 서버: 환경변수 HSDB_TEST_종류 = "서버;포트;아이디;비밀번호;DB" (Oracle 은 끝에 ";서비스 이름" 을 더) 가 있을 때만 돈다 (없으면 그냥 지나간다).</summary>
    public class ServerTests
    {
        static DBManager Open(string Kind)
        {
            string env = Environment.GetEnvironmentVariable("HSDB_TEST_" + Kind.ToUpperInvariant());
            if (string.IsNullOrEmpty(env)) return null;
            var s = env.Split(';');
            var param = new Dictionary<string, string> { { "Port", s[1] } };
            if (s.Length > 5) param["SERVICE_NAME"] = s[5];
            return DBProvider.Get(Kind).Connect(s[0], s[2], s[3], s[4], 10, param);
        }

        static async Task Run(string Kind)
        {
            using (var m = Open(Kind)) if (m != null) await DbScenario.Run(m);
        }

        /// <summary>Extension (특성으로 표 다루기, 쪽 나누기) 을 Oracle 에서.</summary>
        [Fact] public void Oracle_Extension() { using (var m = Open("Oracle")) if (m != null) ExtensionTests.RunOracle(m); }

        [Fact] public Task MSSQL() => Run("MSSQL");
        [Fact] public Task MySQL() => Run("MySQL");
        [Fact] public Task PostgreSQL() => Run("PostgreSQL");
        [Fact] public Task Oracle() => Run("Oracle");
    }
}
