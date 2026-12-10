using System;
using System.Collections.Generic;
using System.Reflection;
#if !NET20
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
    /// DB 종류 하나 (MSSQL / MySQL / Oracle ...) 를 이름 (<see cref="Kind"/>) 으로 고르게 하는 입구.
    /// 종류별 구현은 따로 된 DLL (HS.Database.MSSQL 등) 에 있고, 프로그램은 쓰는 종류의 DLL 만 넣으면 된다.
    /// <para>등록: 종류별 DLL 의 <c>DBProviderXXX.Register()</c> 를 부르거나, <see cref="Get"/> 이 "HS.Database.종류" DLL 을 찾아 스스로 등록한다.</para>
    /// </summary>
    public abstract class DBProvider
    {
        /// <summary>종류 이름 (DBConnection.Kind 와 같은 값).</summary>
        public abstract string Kind { get; }
        public abstract int DefaultPort { get; }
        /// <summary>이 종류의 SQL 쓰기 규칙 (연결 없이).</summary>
        public abstract DBDialect Dialect { get; }
        /// <summary>같은 구현을 가리키는 다른 종류 이름 (예: MySQL 의 "MariaDB").</summary>
        public virtual string[] Aliases { get { return null; } }

        /// <summary>연결을 만든다 (열지는 않음). Param 의 "Port" 는 포트.</summary>
        public abstract DBConnection Create(string Server, string ID, string PW, string DB, int Timeout, DBParamMap Param = null);

        /// <summary>연결 문자열을 그대로 써서 연결을 만든다 (열지 않음).</summary>
        public abstract DBConnection Create(string ConnectionString);

        public DBManager Connect(string Server, string ID, string PW, string DB, int Timeout, DBParamMap Param = null) => Create(Server, ID, PW, DB, Timeout, Param).Open();
#if !NET20
        public Task<DBManager> ConnectAsync(string Server, string ID, string PW, string DB, int Timeout, DBParamMap Param = null) => Create(Server, ID, PW, DB, Timeout, Param).OpenAsync();
#endif

        #region 등록
        static readonly Dictionary<string, DBProvider> Providers = new Dictionary<string, DBProvider>(StringComparer.OrdinalIgnoreCase);

        public static void Register(DBProvider Provider)
        {
            if (Provider == null) throw new ArgumentNullException(nameof(Provider));
            lock (Providers)
            {
                Providers[Provider.Kind] = Provider;
                var aliases = Provider.Aliases;
                for (int i = 0; aliases != null && i < aliases.Length; i++) Providers[aliases[i]] = Provider;
            }
        }

        /// <summary>등록된 종류 이름들.</summary>
        public static string[] Kinds
        {
            get { lock (Providers) { var kinds = new string[Providers.Count]; Providers.Keys.CopyTo(kinds, 0); return kinds; } }
        }

        /// <summary>종류 이름으로 찾는다 (대소문자 안 가림). 등록이 안 됐으면 "HS.Database.종류" DLL 을 읽어 본다 (MySQL 은 HS.Database.MySQL, 없으면 HS.Database.MySqlConnector). 없으면 null.</summary>
        public static DBProvider Get(string Kind)
        {
            if (string.IsNullOrEmpty(Kind)) return null;
            DBProvider provider;
            lock (Providers) if (Providers.TryGetValue(Kind, out provider)) return provider;

            foreach (string name in AssemblyNames(Kind))
            {
                try
                {
                    var assembly = Assembly.Load(new AssemblyName(name));
                    foreach (var type in assembly.GetTypes())
                    {
                        if (type.IsAbstract || !typeof(DBProvider).IsAssignableFrom(type)) continue;
                        Register((DBProvider)Activator.CreateInstance(type, true));
                    }
                }
                catch { /* DLL 이 없거나 못 읽음 */ }
                lock (Providers) if (Providers.TryGetValue(Kind, out provider)) return provider;
            }

            lock (Providers) return Providers.TryGetValue(Kind, out provider) ? provider : null;
        }

        /// <summary>종류 이름으로 찾아볼 DLL 이름들 (먼저 있는 것을 쓴다).</summary>
        static string[] AssemblyNames(string Kind)
        {
            switch (Kind.ToLowerInvariant())
            {
                case "mysql":
                case "mariadb": return new[] { "HS.Database.MySQL", "HS.Database.MySqlConnector" };
                case "postgresql":
                case "postgres":
                case "npgsql": return new[] { "HS.Database.PostgreSQL" };
                case "sqlite": return new[] { "HS.Database.SQLite" };
                case "sqlserver": return new[] { "HS.Database.MSSQL" };
                default: return new[] { "HS.Database." + Kind };
            }
        }
        #endregion
    }
}
