using HS.Database.Command;
using HS.Database.Connection;
using HS.Database.Result;
using Oracle.ManagedDataAccess.Client;
using System;
using System.Data;
using System.Data.Common;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace HS.Database.Manager
{
    public class DBManagerOracle : DBManagerSQL
    {
        private DBConnectionOracle conn;

        readonly DBDialectOracle dialect = new DBDialectOracle();
        public override DBDialect Dialect => dialect;
        /// <summary>표 / 열 이름에 따옴표를 붙일지 (기본 false).</summary>
        public bool EnableQuote { get { return dialect.EnableQuote; } set { dialect.EnableQuote = value; } }

        internal DBManagerOracle(DBConnectionOracle Connector) : base(Connector)
        {
            conn = Connector;
        }

        public override DBCommand Prepare(string SQLQuery) { return new DBCommandOracle(this, SQLQuery); }
        public override DBResult CreateResult(DbCommand Command, DbDataReader Reader) =>
            Reader is OracleDataReader ? new DBResultOracle((OracleDataReader)Reader, (OracleCommand)Command) : new DBResultSQL(Reader, Command);

        #region 10g: LOB 열 읽기
        /// <summary>
        /// LOB (BLOB / CLOB / NCLOB) 열을 조각으로 나눠 읽을지. null (기본) 이면 서버가 10g 이하일 때만.
        /// 10g 에서는 드라이버가 LOB 열이 든 줄을 읽다가 TTC Error 를 내므로, SELECT 를 DBMS_LOB.SUBSTR 조각 질의로 바꿔 쓰고 다시 묶는다.
        /// Execute / ExecuteOnce / Query / GetJSON 과 그 비동기 꼴에 적용된다 (CreateCommand 로 직접 만든 명령에는 적용되지 않음).
        /// 바꿔 쓴 질의는 원래 질의를 FROM (...) 안에 넣으므로, 열 이름이 겹치거나 FOR UPDATE 가 붙은 질의는 쓸 수 없다.
        /// </summary>
        public bool? LobWorkaround { get; set; }

        /// <summary>BLOB 한 조각 크기 (바이트). SQL 의 RAW 는 2000 바이트까지.</summary>
        const int BlobChunk = 2000;
        /// <summary>CLOB 한 조각 크기 (글자). SQL 의 VARCHAR2 는 4000 바이트까지이고 한 글자가 4 바이트일 수 있다.</summary>
        const int ClobChunk = 1000;

        int serverMajor = -1;
        /// <summary>서버가 10g 이하인지 (연결이 열려 있을 때만 알 수 있다).</summary>
        public bool IsLegacyServer
        {
            get
            {
                if (serverMajor < 0)
                {
                    if (conn.Connector.State != ConnectionState.Open) return false;
                    string version = conn.Connector.ServerVersion;
                    int dot = version == null ? -1 : version.IndexOf('.');
                    if (dot < 1 || !int.TryParse(version.Substring(0, dot), out serverMajor)) serverMajor = 0;
                }
                return serverMajor > 0 && serverMajor <= 10;
            }
        }

        bool UseLobWorkaround(string SQLQuery)
        {
            if (LobWorkaround == false) return false;
            if (LobWorkaround == null && !IsLegacyServer) return false;
            // 줄을 돌려주는 질의만 (다른 문장을 미리 실행해 보지 않도록)
            string head = SQLQuery.TrimStart(' ', '\t', '\r', '\n', '(');
            return head.StartsWith("SELECT", StringComparison.OrdinalIgnoreCase) || head.StartsWith("WITH", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>질의를 실행해 읽개를 연다. LOB 열이 있으면 (그리고 우회가 켜져 있으면) 조각 질의로 바꿔 실행한다.</summary>
        DbDataReader OpenReader(string SQLQuery, DBParam[] Params, out DbCommand Command)
        {
            string rewritten; string[] names, typeNames; Type[] types; int[] kinds;
            Command = CreateCommand(PrepareLob(SQLQuery, Params, out names, out typeNames, out types, out kinds, out rewritten) ? rewritten : SQLQuery, Params);
            try
            {
                var reader = Command.ExecuteReader();
                return rewritten == null ? reader : new OracleLobChunkReader(reader, names, typeNames, types, kinds);
            }
            catch { Command.Dispose(); throw; }
        }
        async Task<DbDataReader> OpenReaderAsync(string SQLQuery, DBParam[] Params, CancellationToken Cancel, Action<DbCommand> SetCommand)
        {
            string rewritten; string[] names, typeNames; Type[] types; int[] kinds;
            var cmd = CreateCommand(PrepareLob(SQLQuery, Params, out names, out typeNames, out types, out kinds, out rewritten) ? rewritten : SQLQuery, Params);
            try
            {
                var reader = await cmd.ExecuteReaderAsync(Cancel).ConfigureAwait(false);
                SetCommand(cmd);
                return rewritten == null ? reader : new OracleLobChunkReader(reader, names, typeNames, types, kinds);
            }
            catch { cmd.Dispose(); throw; }
        }

        /// <summary>질의의 열을 미리 알아보고 (줄은 읽지 않음) LOB 열이 있으면 바꿔 쓴 질의를 만든다.</summary>
        bool PrepareLob(string SQLQuery, DBParam[] Params, out string[] Names, out string[] TypeNames, out Type[] Types, out int[] Kinds, out string Rewritten)
        {
            Names = TypeNames = null; Types = null; Kinds = null; Rewritten = null;
            if (!UseLobWorkaround(SQLQuery)) return false;
            bool any = false;
            using (var probe = CreateCommand(SQLQuery, Params))
            using (var reader = probe.ExecuteReader(CommandBehavior.SchemaOnly))
            {
                int count = reader.FieldCount;
                Names = new string[count]; TypeNames = new string[count]; Types = new Type[count]; Kinds = new int[count];
                for (int i = 0; i < count; i++)
                {
                    Names[i] = reader.GetName(i); TypeNames[i] = reader.GetDataTypeName(i); Types[i] = reader.GetFieldType(i);
                    string type = TypeNames[i] == null ? "" : TypeNames[i].ToUpperInvariant();
                    Kinds[i] = type == "BLOB" ? OracleLobChunkReader.Blob : type == "CLOB" || type == "NCLOB" ? OracleLobChunkReader.Clob : OracleLobChunkReader.Plain;
                    if (Kinds[i] != OracleLobChunkReader.Plain) any = true;
                }
            }
            if (!any) return false;
            Rewritten = BuildLobSQL(SQLQuery, Names, Kinds);
            return true;
        }

        /// <summary>
        /// 원래 질의의 줄마다 번호 (ROWNUM) 를 붙이고, 가장 긴 LOB 의 조각 수만큼 줄을 늘려 조각을 읽는 질의.
        /// 조각 수는 줄마다 다르므로 줄의 값을 쓰는 모음 (TABLE(CAST(MULTISET ...))) 으로 만든다 — 10g 에서 되는 방법.
        /// </summary>
        internal static string BuildLobSQL(string SQLQuery, string[] Names, int[] Kinds)
        {
            var select = new StringBuilder("SELECT ");
            var most = new StringBuilder();
            for (int i = 0; i < Names.Length; i++)
            {
                string col = "q.\"" + Names[i].Replace("\"", "\"\"") + "\"";
                if (Kinds[i] == OracleLobChunkReader.Plain) { select.Append(col).Append(" hs_c").Append(i).Append(", "); continue; }
                int size = Kinds[i] == OracleLobChunkReader.Blob ? BlobChunk : ClobChunk;
                select.Append("DBMS_LOB.GETLENGTH(").Append(col).Append(") hs_l").Append(i).Append(", ");
                select.Append("DBMS_LOB.SUBSTR(").Append(col).Append(", ").Append(size).Append(", (n.COLUMN_VALUE - 1) * ").Append(size).Append(" + 1) hs_c").Append(i).Append(", ");
                most.Append(", CEIL(NVL(DBMS_LOB.GETLENGTH(").Append(col).Append("), 0) / ").Append(size).Append(")");
            }
            select.Append("q.hs_rn, n.COLUMN_VALUE hs_ck FROM (SELECT q0.*, ROWNUM hs_rn FROM (").Append(SQLQuery.TrimEnd().TrimEnd(';')).Append(") q0) q, ");
            select.Append("TABLE(CAST(MULTISET(SELECT LEVEL FROM DUAL CONNECT BY LEVEL <= GREATEST(1").Append(most).Append(")) AS SYS.ODCINUMBERLIST)) n ");
            select.Append("ORDER BY q.hs_rn, n.COLUMN_VALUE");
            return select.ToString();
        }

        public override DBResult Execute(string SQLQuery, params DBParam[] param)
        {
            DbCommand cmd;
            var reader = OpenReader(SQLQuery, param, out cmd);
            return CreateResult(cmd, reader);
        }
        public override Task<DBResult> ExecuteAsync(string SQLQuery, params DBParam[] param) => ExecuteAsync(SQLQuery, CancellationToken.None, param);
        public override async Task<DBResult> ExecuteAsync(string SQLQuery, CancellationToken Cancel, params DBParam[] param)
        {
            DbCommand cmd = null;
            var reader = await OpenReaderAsync(SQLQuery, param, Cancel, c => cmd = c).ConfigureAwait(false);
            return CreateResult(cmd, reader);
        }
        public override object ExecuteOnce(string SQLQuery, params DBParam[] param)
        {
            if (!UseLobWorkaround(SQLQuery)) return base.ExecuteOnce(SQLQuery, param);
            DbCommand cmd;
            using (var reader = OpenReader(SQLQuery, param, out cmd))
            using (cmd) return reader.Read() ? reader.GetValue(0) : null;
        }
        public override Task<object> ExecuteOnceAsync(string SQLQuery, params DBParam[] param) => ExecuteOnceAsync(SQLQuery, CancellationToken.None, param);
        public override async Task<object> ExecuteOnceAsync(string SQLQuery, CancellationToken Cancel, params DBParam[] param)
        {
            if (!UseLobWorkaround(SQLQuery)) return await base.ExecuteOnceAsync(SQLQuery, Cancel, param).ConfigureAwait(false);
            DbCommand cmd = null;
            using (var reader = await OpenReaderAsync(SQLQuery, param, Cancel, c => cmd = c).ConfigureAwait(false))
            using (cmd) return await reader.ReadAsync(Cancel).ConfigureAwait(false) ? reader.GetValue(0) : null;
        }
        public override string GetJSON(string SQLQuery, bool Bracket = true, params DBParam[] param)
        {
            DbCommand cmd;
            using (var reader = OpenReader(SQLQuery, param, out cmd))
            using (cmd) return HS.Utils.DBUtils.ToJSON(reader, Bracket);
        }
        #endregion

        #region ExecuteRaw
        /// <summary>명령만 만든다 (트랜잭션 중이면 그 트랜잭션으로).</summary>
        public OracleCommand Build(string SQLQuery, params DBParam[] param) { return (OracleCommand)CreateCommand(SQLQuery, param); }
        public int ExecuteRawNonQuery(string SQLQuery, params DBParam[] param) => ExecuteNonQuery(SQLQuery, param);
        public Task<int> ExecuteRawNonQueryAsync(string SQLQuery, params DBParam[] param) => ExecuteNonQueryAsync(SQLQuery, param);
        #endregion

        /// <summary>
        /// 매개변수를 이름으로 묶는다 (기본 true). false 면 드라이버 기본값인 순서대로 —
        /// 그때는 같은 이름을 SQL 에 두 번 쓸 수 없고 넣는 순서가 SQL 과 같아야 한다.
        /// </summary>
        public bool BindByName { get; set; } = true;
        /// <summary>LOB 을 처음에 함께 읽어 올 크기 (0 은 드라이버 기본값, -1 은 통째로).</summary>
        public int InitialLOBFetchSize { get; set; } = 0;

        public override DbCommand CreateCommand(string SQLQuery, params DBParam[] Params)
        {
            var cmd = (OracleCommand)base.CreateCommand(SQLQuery, Params);
            if (BindByName) cmd.BindByName = true;
            if (InitialLOBFetchSize != 0) cmd.InitialLOBFetchSize = InitialLOBFetchSize;
            // 10g: 4000 바이트를 넘는 글자를 보통 글자 매개변수로 보내면 서버가 내부 오류 (ORA-00600) 를 낸다 → CLOB 으로 보낸다
            if (IsLegacyServer)
                foreach (OracleParameter param in cmd.Parameters)
                {
                    var text = param.Value as string;
                    if (text == null || text.Length <= 1000 || Encoding.UTF8.GetByteCount(text) <= 4000) continue;
                    if (param.OracleDbType == OracleDbType.Varchar2 || param.OracleDbType == OracleDbType.Char) param.OracleDbType = OracleDbType.Clob;
                    else if (param.OracleDbType == OracleDbType.NVarchar2 || param.OracleDbType == OracleDbType.NChar) param.OracleDbType = OracleDbType.NClob;
                }
            return cmd;
        }

        /// <summary>INSERT ... RETURNING 열 INTO 로 새 값을 읽는다 (수로 된 열).</summary>
        public override object ExecuteInsertKey(string SQLQuery, string KeyColumn, params DBParam[] param)
        {
            if (string.IsNullOrEmpty(KeyColumn)) throw new System.ArgumentNullException(nameof(KeyColumn));
            using (var cmd = (OracleCommand)CreateCommand(BuildInsertKeySQL(SQLQuery, KeyColumn), param))
            {
                cmd.BindByName = true;
                var key = new OracleParameter(":hs_new_key", OracleDbType.Decimal) { Direction = System.Data.ParameterDirection.Output };
                cmd.Parameters.Add(key);
                cmd.ExecuteNonQuery();
                object value = key.Value;
                if (value == null || value is System.DBNull) return null;
                if (value is Oracle.ManagedDataAccess.Types.OracleDecimal)
                {
                    var number = (Oracle.ManagedDataAccess.Types.OracleDecimal)value;
                    return number.IsNull ? null : (object)number.Value;
                }
                return value;
            }
        }
        internal string BuildInsertKeySQL(string SQLQuery, string KeyColumn) => SQLQuery.TrimEnd().TrimEnd(';') + " RETURNING " + GetQuote(KeyColumn) + " INTO :hs_new_key";

        /// <summary>트랜잭션 없이 명령만 만든다 (옛 API — 새 코드는 CreateCommand).</summary>
        public static OracleCommand CommandBuilder(OracleConnection Connect, string SQLQuery, params DBParam[] Params)
        {
            var cmd = new OracleCommand(SQLQuery, Connect);
            for (int i = 0; Params != null && i < Params.Length; i++) cmd.Parameters.Add(Params[i].ToParameter(cmd));
            return cmd;
        }
    }
}
