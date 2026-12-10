using System;
#if !NET20
using System.Threading;
using System.Threading.Tasks;
#endif
#if NET20
using DBParamMap = System.Collections.Generic.IDictionary<string, string>;
#else
using DBParamMap = System.Collections.Generic.IReadOnlyDictionary<string, string>;
#endif

namespace HS.Database
{
    /// <summary>
    /// 연결 공장: 접속 정보만 들고 있다가 <see cref="Open"/> 할 때마다 새 연결 (관리자) 을 준다.
    /// 관리자 하나는 한 번에 한 스레드만 써야 하므로, 여러 스레드 / 요청이 같이 쓰는 프로그램은
    /// 이 객체 하나를 나눠 갖고 작업마다 <c>using (var db = factory.Open()) { ... }</c> 로 쓴다
    /// (드라이버의 연결 풀이 실제 연결을 다시 쓴다). 이 클래스는 여러 스레드가 같이 써도 된다.
    /// </summary>
    public sealed class DBFactory
    {
        public DBFactory(DBProvider Provider, string Server, string ID, string PW, string DB, int Timeout = 15, DBParamMap Param = null)
        {
            if (Provider == null) throw new ArgumentNullException(nameof(Provider));
            this.Provider = Provider; this.Server = Server; this.ID = ID; this.PW = PW; this.DB = DB; this.Timeout = Timeout; this.Param = Param;
        }
        /// <summary>연결 문자열을 그대로 쓰는 공장.</summary>
        public DBFactory(DBProvider Provider, string ConnectionString)
        {
            if (Provider == null) throw new ArgumentNullException(nameof(Provider));
            if (string.IsNullOrEmpty(ConnectionString)) throw new ArgumentNullException(nameof(ConnectionString));
            this.Provider = Provider; this.ConnectionString = ConnectionString;
        }
        /// <summary>그대로 쓸 연결 문자열 (없으면 null — Server / ID 등으로 만든다).</summary>
        public string ConnectionString { get; private set; }

        /// <summary>종류 이름으로 만든다 (종류를 찾지 못하면 예외).</summary>
        public static DBFactory Create(string Kind, string Server, string ID, string PW, string DB, int Timeout = 15, DBParamMap Param = null)
        {
            var provider = DBProvider.Get(Kind);
            if (provider == null) throw new NotSupportedException("DB 종류를 찾을 수 없습니다: " + Kind + " (HS.Database." + Kind + " DLL 이 있는지 확인하세요)");
            return new DBFactory(provider, Server, ID, PW, DB, Timeout, Param);
        }

        public DBProvider Provider { get; private set; }
        public string Kind { get { return Provider.Kind; } }
        public DBDialect Dialect { get { return Provider.Dialect; } }
        public string Server { get; private set; }
        public string ID { get; private set; }
        public string PW { get; private set; }
        public string DB { get; private set; }
        /// <summary>연결을 기다리는 시간 (초).</summary>
        public int Timeout { get; private set; }
        public DBParamMap Param { get; private set; }

        /// <summary>여는 관리자마다 줄 명령 시간 제한 (초). 음수 (기본) 는 드라이버 기본값.</summary>
        public int CommandTimeout { get; set; } = -1;

        /// <summary>연결을 만들기만 한다 (열지 않음).</summary>
        public DBConnection CreateConnection() => ConnectionString != null ? Provider.Create(ConnectionString) : Provider.Create(Server, ID, PW, DB, Timeout, Param);

        /// <summary>새 연결을 연다. 닫는 것 (Dispose) 은 받은 쪽.</summary>
        public DBManager Open() => Setup(CreateConnection().Open());
#if !NET20
        public Task<DBManager> OpenAsync() => OpenAsync(CancellationToken.None);
        public async Task<DBManager> OpenAsync(CancellationToken Cancel) => Setup(await CreateConnection().OpenAsync(Cancel).ConfigureAwait(false));
#endif
        DBManager Setup(DBManager Manager) { if (CommandTimeout >= 0) Manager.CommandTimeout = CommandTimeout; return Manager; }

        /// <summary>열 수 있는지 (실패하면 Error 에 까닭).</summary>
        public bool TryOpen(out Exception Error)
        {
            try { using (Open()) { } Error = null; return true; }
            catch (Exception ex) { Error = ex; return false; }
        }
    }
}
