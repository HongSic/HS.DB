using HS.Database;
using HS.Database.Command;
using HS.Database.Manager;
using HS.Database.Param;
using HS.Database.Result;
using System;
using System.Collections.Generic;
using System.Data;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace HS.Database.Tests
{
    /// <summary>어느 DB 에서나 같아야 하는 동작. 표 hsdb_test 를 만들고 끝에 지운다.</summary>
    public static class DbScenario
    {
        const string T = "hsdb_test";

        static string CreateSQL(string Kind)
        {
            switch (Kind)
            {
                case "SQLite": return "CREATE TABLE " + T + " (id INTEGER PRIMARY KEY AUTOINCREMENT, name TEXT, at TEXT, data BLOB, num REAL)";
                case "MSSQL": return "CREATE TABLE " + T + " (id INT IDENTITY(1,1) PRIMARY KEY, name NVARCHAR(100), at DATETIME2(3), data VARBINARY(MAX), num FLOAT)";
                case "MySQL": return "CREATE TABLE " + T + " (id INT AUTO_INCREMENT PRIMARY KEY, name VARCHAR(100), at DATETIME(3), data LONGBLOB, num DOUBLE) CHARACTER SET utf8mb4";
                case "PostgreSQL": return "CREATE TABLE " + T + " (id SERIAL PRIMARY KEY, name VARCHAR(100), at TIMESTAMP(3), data BYTEA, num DOUBLE PRECISION)";
                // IDENTITY 열은 12c 부터라 쓰지 않는다: 10g 에서도 되는 시퀀스 + 트리거 (OracleExtra)
                case "Oracle": return "CREATE TABLE " + T + " (id NUMBER PRIMARY KEY, name NVARCHAR2(100), at TIMESTAMP(3), data BLOB, num BINARY_DOUBLE)";
                default: throw new NotSupportedException(Kind);
            }
        }

        /// <summary>Oracle 10g 방식의 자동 번호: 시퀀스와, 넣기 전에 id 를 채우는 트리거.</summary>
        static readonly string[] OracleExtra =
        {
            "CREATE SEQUENCE " + T + "_seq START WITH 1 INCREMENT BY 1 NOCACHE",
            "CREATE OR REPLACE TRIGGER " + T + "_bi BEFORE INSERT ON " + T + " FOR EACH ROW BEGIN IF :NEW.id IS NULL THEN SELECT " + T + "_seq.NEXTVAL INTO :NEW.id FROM DUAL; END IF; END;",
        };

        static void Drop(DBManager m)
        {
            try { m.ExecuteNonQuery("DROP TABLE " + T); } catch { }
            if (m.Kind == "Oracle") try { m.ExecuteNonQuery("DROP SEQUENCE " + T + "_seq"); } catch { }
        }

        public static async Task Run(DBManager m)
        {
            string kind = m.Kind, p = m.GetStatementPrefix();
            bool oracle = kind == "Oracle";
            string from1 = oracle ? " FROM DUAL" : "";
            var when = new DateTime(2026, 3, 4, 15, 6, 7, 89);
            var blob = new byte[70000]; for (int i = 0; i < blob.Length; i++) blob[i] = (byte)(i * 7);
            string insert = $"INSERT INTO {T} (name, at, data, num) VALUES ({p}name, {p}at, {p}data, {p}num)";

            Drop(m);
            m.ExecuteNonQuery(CreateSQL(kind));
            if (oracle)
            {
                // 트리거 본문의 :NEW 는 매개변수가 아니므로 이름으로 묶지 않고 실행한다
                var om = (HS.Database.Manager.DBManagerOracle)m;
                bool bind = om.BindByName; om.BindByName = false;
                try { foreach (string sql in OracleExtra) m.ExecuteNonQuery(sql); } finally { om.BindByName = bind; }
            }
            try
            {
                // 매개변수 (한글, 따옴표, 날짜, BLOB) 와 새 행 번호
                var args = new DBParam[] { new DBParamSQL(p + "name", "O'Brien 한글"), new DBParamSQL(p + "at", when, DbType.DateTime), new DBParamSQL(p + "data", blob, DbType.Binary), new DBParamSQL(p + "num", 1.5) };
                if (oracle) Assert.Equal(1L, Convert.ToInt64(m.ExecuteInsertKey(insert, "id", args)));
                else
                {
                    Assert.Equal(1L, Convert.ToInt64(m.ExecuteInsertKey(insert, "id", args)));
                    Assert.Equal(2L, Convert.ToInt64(await m.ExecuteInsertAsync(insert + ";", new DBParamSQL(p + "name", null), new DBParamSQL(p + "at", null, DbType.DateTime), new DBParamSQL(p + "data", null, DbType.Binary), new DBParamSQL(p + "num", null, DbType.Double))));
                }
                if (oracle) m.ExecuteNonQuery(insert, new DBParamSQL(p + "name", null), new DBParamSQL(p + "at", null, DbType.DateTime), new DBParamSQL(p + "data", null, DbType.Binary), new DBParamSQL(p + "num", null, DbType.Double));

                using (DBResult r = m.Execute($"SELECT id, name, at, data, num FROM {T} ORDER BY id"))
                {
                    Assert.Equal(5, r.ColumnsCount);
                    Assert.True(r.MoveNext());
                    Assert.Equal(1, r.Get<int>(0));
                    Assert.Equal("O'Brien 한글", r.Get<string>("name"));
                    Assert.Equal(when, r.Get<DateTime>(2));
                    Assert.Equal(blob, r.Get<byte[]>("data"));
                    Assert.Equal(1.5, r.Get<double>(4));
                    Assert.True(r.MoveNext());
                    Assert.True(r.IsNull("name"));
                    Assert.Null(r.Get<string>(1));
                    Assert.Null(r.Get<double?>("num"));
                    Assert.Equal(-1, r.Get<int>("num", -1));
                    Assert.False(r.MoveNext());
                }

                // 매개변수 없이 값을 SQL 에 쓰는 길 (Unsafe 계열이 쓰는 GetDBValue)
                m.ExecuteNonQuery($"INSERT INTO {T} (name, at, data, num) VALUES ({m.GetDBValue("it's \\ back")}, {m.GetDBValue(when)}, {m.GetDBValue(new byte[] { 1, 2, 255 })}, {m.GetDBValue(2.25)})");
                using (var r = m.Execute($"SELECT name, at, data, num FROM {T} WHERE id = {p}id", new DBParamSQL(p + "id", 3)))
                {
                    Assert.True(r.MoveNext());
                    Assert.Equal("it's \\ back", r.Get<string>(0));
                    Assert.Equal(when, r.Get<DateTime>(1));
                    Assert.Equal(new byte[] { 1, 2, 255 }, r.Get<byte[]>(2));
                    Assert.Equal(2.25, r.Get<double>(3));
                }

                // 트랜잭션: 되돌리기 / Commit 없이 닫기 / 확정
                using (var tx = m.BeginTransaction())
                {
                    Assert.True(m.IsTransactionMode);
                    Assert.Throws<InvalidOperationException>(() => m.BeginTransaction());   // 한 번에 하나
                    m.ExecuteNonQuery($"DELETE FROM {T}");
                    Assert.Equal(0L, m.ExecuteOnce<long>($"SELECT COUNT(*) FROM {T}"));
                    tx.Rollback();
                    Assert.True(tx.IsCompleted);
                    Assert.Throws<InvalidOperationException>(() => tx.Commit());
                }
                Assert.False(m.IsTransactionMode);
                Assert.Equal(3L, m.ExecuteOnce<long>($"SELECT COUNT(*) FROM {T}"));
                try
                {
                    using (m.BeginTransaction())
                    {
                        m.ExecuteNonQuery($"DELETE FROM {T}");
                        throw new ApplicationException("중간에 실패");
                    }
                }
                catch (ApplicationException) { }
                Assert.False(m.IsTransactionMode);
                Assert.Equal(3L, m.ExecuteOnce<long>($"SELECT COUNT(*) FROM {T}"));   // Commit 없이 닫히면 되돌린다
                using (var tx = m.BeginTransaction(IsolationLevel.Serializable))
                {
                    m.ExecuteNonQuery($"DELETE FROM {T} WHERE id = {p}id", new DBParamSQL(p + "id", 2));
                    tx.Commit();
                }
                Assert.Equal(2L, await m.ExecuteOnceAsync<long>($"SELECT COUNT(*) FROM {T}", CancellationToken.None));

                // foreach / 한 줄씩 바꿔 읽기
                var ids = new List<int>();
                using (var r = m.Execute($"SELECT id, name FROM {T} ORDER BY id")) foreach (var row in r) ids.Add(row.Get<int>("id"));
                Assert.Equal(new[] { 1, 3 }, ids);
                Assert.Equal(new[] { "O'Brien 한글", "it's \\ back" }, m.Query($"SELECT name FROM {T} ORDER BY id", row => row.Get<string>(0)));
                Assert.Equal(new[] { 3 }, await m.QueryAsync($"SELECT id FROM {T} WHERE id > {p}id", row => row.Get<int>(0), new DBParamSQL(p + "id", 1)));
                Assert.Equal(3, m.QueryFirst($"SELECT id FROM {T} ORDER BY id DESC", row => row.Get<int>(0)));
                Assert.Null(m.QueryFirst($"SELECT name FROM {T} WHERE id = -1", row => row.Get<string>(0)));
                Assert.Null(m.ExecuteOnce<int?>($"SELECT num FROM {T} WHERE id = -1"));

                // 객체 매개변수 ("@이름" / ":이름" 을 이 DB 의 접두어로, 목록 펼치기) + 줄을 객체로
                var items = m.Query<ScenarioRow>($"SELECT id, name, at, num FROM {T} WHERE id IN @ids AND id >= @min ORDER BY id", new { ids = new[] { 1, 3, 99 }, min = 1 });
                Assert.Equal(2, items.Count);
                Assert.Equal(1, items[0].Id);
                Assert.Equal("O'Brien 한글", items[0].Name);
                Assert.Equal(1.5, items[0].Num);
                Assert.NotNull(items[0].At);
                Assert.Equal(3, items[1].Id);
                Assert.Empty(m.Query<int>($"SELECT id FROM {T} WHERE id IN @ids", new { ids = new int[0] }));
                Assert.Equal(new[] { 3 }, await m.QueryAsync<int>($"SELECT id FROM {T} WHERE id > :id", new { id = 1 }));
                Assert.Equal(3L, m.ExecuteScalar<long>($"SELECT MAX(id) FROM {T} WHERE name <> @n", new { n = "없음" }));
                Assert.Equal(1, m.ExecuteNonQuery($"UPDATE {T} SET num = num WHERE id = @id", new { id = 3, unused = 0 }));
                Assert.Equal(3, m.QuerySingle<ScenarioRow>($"SELECT id FROM {T} WHERE id = @id", new { id = 3 }).Id);
                Assert.Null(await m.QueryFirstAsync<ScenarioRow>($"SELECT id FROM {T} WHERE id = @id", new { id = -1 }));

                // 쪽 나누기: id 1, 3 중 둘째
                using (var r = await m.ExecuteAsync(m.ApplyLimitBuild($"SELECT id FROM {T} ORDER BY id", 1, 1)))
                {
                    Assert.True(r.MoveNext());
                    Assert.Equal(3, r.Get<int>(0));
                    Assert.False(r.MoveNext());
                }

                // 준비된 명령
                using (DBCommand cmd = m.Prepare($"SELECT name FROM {T} WHERE id = {p}id"))
                {
                    cmd.Add(p + "id", 1);
                    cmd.CommandTimeout = 11;
                    Assert.Equal(11, cmd.CommandTimeout);
                    Assert.Equal("O'Brien 한글", (string)cmd.ExecuteOnce());
                }

                // 시간 제한이 명령에 들어가는지
                m.CommandTimeout = 7;
                using (var cmd = ((DBManagerSQL)m).CreateCommand("SELECT 1" + from1)) Assert.Equal(7, cmd.CommandTimeout);
                m.CommandTimeout = -1;

                // 취소
                using (var cts = new CancellationTokenSource())
                {
                    cts.Cancel();
                    await Assert.ThrowsAnyAsync<OperationCanceledException>(() => m.ExecuteOnceAsync("SELECT 1" + from1, cts.Token));
                    await Assert.ThrowsAnyAsync<OperationCanceledException>(() => m.ExecuteAsync("SELECT 1" + from1, cts.Token));
                    await Assert.ThrowsAnyAsync<OperationCanceledException>(() => m.ExecuteNonQueryAsync($"DELETE FROM {T} WHERE id = -1", cts.Token));
                }
                Assert.Equal(2L, Convert.ToInt64(m.ExecuteOnce($"SELECT COUNT(*) FROM {T}")));   // 취소 뒤에도 연결은 멀쩡

                // JSON
                string json = m.GetJSON($"SELECT id FROM {T} ORDER BY id");
                Assert.Contains("1", json); Assert.Contains("3", json);
            }
            finally
            {
                Drop(m);
            }
        }
    }

    /// <summary>공통 시나리오의 표 한 줄 (객체로 읽기 시험).</summary>
    public class ScenarioRow
    {
        public long Id { get; set; }
        public string Name { get; set; }
        public DateTime? At { get; set; }
        public double? Num { get; set; }
    }
}
