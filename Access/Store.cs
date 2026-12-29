using Microsoft.Data.Sqlite;
using System.Security.Cryptography;

namespace BlankLink.Access;

public sealed record Person(long Id,string First,string Last,string UserName,bool Premium)
{
    public string Name => $"{First} {Last}".Trim();
    public string Handle => UserName.Length>0?"@"+UserName:Name;
}
public sealed record Member(Person Person,string Login,long Joined,long? LastLogin);
public sealed record Service(long BotId,string UserName,long? OwnerId,long Offset,long OffsetDate)
{
    public bool Active=>OwnerId is >0;
}
public sealed record Account(long Id,string Login,string Name,long Until);
public sealed class Credentials(string login,string password)
{
    public string Login {get;}=login;
    public string Password {get;}=password;
}
public sealed class Grant(Account account,string token)
{
    public Account Account {get;}=account;
    public string Token {get;}=token;
}

public sealed class Store
{
    private readonly string dsn;
    private readonly TimeProvider time;
    private const int Cost=600_000;
    private const string Fields="tg,first,last,username,premium,login,joined,last_login";
    private long Now=>time.GetUtcNow().ToUnixTimeSeconds();
    public string Folder {get;}
    public string DatabaseFile=>Path.Combine(Folder,"accounts.sqlite3");
    public static string DefaultFolder=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Blank_link");

    public Store(string? directory=null,TimeProvider? clock=null)
    {
        time=clock??TimeProvider.System;
        Folder=Path.GetFullPath(directory??DefaultFolder);
        Directory.CreateDirectory(Folder);
        dsn=new SqliteConnectionStringBuilder{DataSource=DatabaseFile,Mode=SqliteOpenMode.ReadWriteCreate,
            ForeignKeys=true,DefaultTimeout=5,Pooling=false}.ToString();
        using var c=Open();
        using var cmd=Command(c,"""
            PRAGMA journal_mode=WAL;
            PRAGMA secure_delete=ON;
            CREATE TABLE IF NOT EXISTS service(
                id INTEGER PRIMARY KEY CHECK(id=1), bot INTEGER NOT NULL,
                username TEXT NOT NULL, owner INTEGER, position INTEGER NOT NULL DEFAULT 0, touched INTEGER NOT NULL DEFAULT 0);
            CREATE TABLE IF NOT EXISTS users(
                tg INTEGER PRIMARY KEY, first TEXT NOT NULL,last TEXT NOT NULL,username TEXT NOT NULL,
                premium INTEGER NOT NULL, login TEXT NOT NULL UNIQUE COLLATE NOCASE,
                salt BLOB NOT NULL, digest BLOB NOT NULL, joined INTEGER NOT NULL, last_login INTEGER,
                fails INTEGER NOT NULL DEFAULT 0, locked_until INTEGER NOT NULL DEFAULT 0,
                changed INTEGER NOT NULL);
            CREATE TABLE IF NOT EXISTS sessions(
                digest BLOB PRIMARY KEY, member INTEGER NOT NULL REFERENCES users(tg) ON DELETE CASCADE,
                expires INTEGER NOT NULL);
            CREATE INDEX IF NOT EXISTS session_member ON sessions(member);
            CREATE INDEX IF NOT EXISTS member_date ON users(joined DESC,tg);
            """);
        cmd.ExecuteNonQuery();
        using var clean=Command(c,"DELETE FROM sessions WHERE expires<=$v",("$v",Now));clean.ExecuteNonQuery();
    }
    private SqliteConnection Open()
    {
        var c=new SqliteConnection(dsn);
        try
        {
            c.Open();
            using var p=c.CreateCommand();
            p.CommandText="PRAGMA trusted_schema=OFF; PRAGMA secure_delete=ON;";
            p.ExecuteNonQuery();return c;
        }
        catch{c.Dispose();throw;}
    }
    private static SqliteCommand Command(SqliteConnection c,string sql,params (string Name,object Value)[] values)
    {
        var cmd=c.CreateCommand();cmd.CommandText=sql;
        foreach(var (name,value) in values)cmd.Parameters.AddWithValue(name,value);
        return cmd;
    }
    private static int Exec(SqliteConnection c,SqliteTransaction? tx,string sql,params (string Name,object Value)[] values)
    {
        using var cmd=Command(c,sql,values);cmd.Transaction=tx;return cmd.ExecuteNonQuery();
    }
    public Service? ReadService()
    {
        using var c=Open();
        using var q=Command(c,"SELECT bot,username,owner,position,touched FROM service WHERE id=1");
        using var r=q.ExecuteReader();
        return r.Read()?new Service(r.GetInt64(0),r.GetString(1),r.IsDBNull(2)?null:r.GetInt64(2),r.GetInt64(3),r.GetInt64(4)):null;
    }
    public void Configure(long id,string userName)
    {
        if(id<=0||!ValidName(userName))throw new ArgumentException("Некорректный бот.");
        using var c=Open();using var tx=c.BeginTransaction();
        Exec(c,tx,"INSERT OR IGNORE INTO service(id,bot,username) VALUES(1,$b,$u)",("$b",id),("$u",userName));
        if(Exec(c,tx,"UPDATE service SET username=$u WHERE id=1 AND bot=$b",("$u",userName),("$b",id))!=1)
            throw new InvalidOperationException("С этой базой уже связан другой бот.");
        tx.Commit();
    }
    public static bool ValidName(string? name)=>name is {Length:>=4 and <=64} &&
        name.All(c=>char.IsAsciiLetterOrDigit(c)||c=='_');
    public bool BindOwner(long bot,long tg)
    {
        if(tg<=0||bot<=0)return false;
        using var c=Open();return Exec(c,null,"UPDATE service SET owner=$id WHERE bot=$bot AND owner IS NULL",
            ("$id",tg),("$bot",bot))==1;
    }
    public void Acknowledge(long bot,long next)
    {
        using var c=Open();
        Exec(c,null,"UPDATE service SET position=$next,touched=$now WHERE bot=$id",
            ("$next",next),("$now",Now),("$id",bot));
    }
    private static Member Record(SqliteDataReader r)=>new(new(r.GetInt64(0),r.GetString(1),
        r.GetString(2),r.GetString(3),r.GetInt64(4)>0),r.GetString(5),r.GetInt64(6),
        r.IsDBNull(7)?null:r.GetInt64(7));
    public Member? Find(long id)
    {
        using var c=Open();
        using var q=Command(c,"SELECT "+Fields+" FROM users WHERE tg=$i",("$i",id));
        using var r=q.ExecuteReader();return r.Read()?Record(r):null;
    }
    public int Count()
    {
        using var c=Open();using var q=Command(c,"SELECT COUNT(*) FROM users");
        return Convert.ToInt32(q.ExecuteScalar());
    }
    public List<Member> Page(int start,int length)
    {
        using var c=Open();
        using var q=Command(c,"SELECT "+Fields+" FROM users ORDER BY joined DESC,tg LIMIT $n OFFSET $start",
            ("$n",Math.Clamp(length,1,25)),("$start",Math.Max(0,start)));
        using var r=q.ExecuteReader();
        var rows=new List<Member>();while(r.Read())rows.Add(Record(r));
        return rows;
    }
    public void Refresh(Person p)
    {
        using var c=Open();
        Exec(c,null,"UPDATE users SET first=$f,last=$l,username=$u,premium=$p WHERE tg=$i",
            ("$f",p.First),("$l",p.Last),("$u",p.UserName),("$p",p.Premium),("$i",p.Id));
    }
    private static byte[] Hash(string pass,byte[] salt)
        =>Rfc2898DeriveBytes.Pbkdf2(pass,salt,Cost,HashAlgorithmName.SHA256,32);

    public Credentials? Issue(Person p,bool reset)
    {
        if(p.Id<=0||ReadService()?.Active!=true)return null;
        var current=Find(p.Id);
        if(reset!=(current!=null))return null;
        var login=current?.Login??("bl-"+RandomNumberGenerator.GetHexString(12,true));
        var pass=RandomNumberGenerator.GetString("ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789",22);
        var salt=RandomNumberGenerator.GetBytes(24);
        var digest=Hash(pass,salt);
        using var c=Open();using var tx=c.BeginTransaction();
        if(reset)
        {
            if(Exec(c,tx,"""
                UPDATE users SET salt=$s,digest=$h,fails=0,locked_until=0,changed=$t
                 WHERE tg=$i AND login=$login AND changed<=$t-30
                """,("$s",salt),("$h",digest),("$t",Now),("$i",p.Id),("$login",login))!=1)return null;
            Exec(c,tx,"DELETE FROM sessions WHERE member=$i",("$i",p.Id));
        }
        else
        {
            if(Exec(c,tx,"""
                INSERT OR IGNORE INTO users(tg,first,last,username,premium,login,salt,digest,joined,changed)
                VALUES($i,$f,$l,$u,$p,$login,$s,$h,$t,$t)
                """,("$f",p.First),("$l",p.Last),("$u",p.UserName),("$p",p.Premium),
                ("$login",login),("$s",salt),("$h",digest),("$t",Now),("$i",p.Id))!=1)return null;
        }
        tx.Commit();
        return new(login,pass);
    }
    public bool Remove(long id)
    {
        using var c=Open();
        return Exec(c,null,"DELETE FROM users WHERE tg=$i",("$i",id))==1;
    }
    private static byte[] Fingerprint(string token)=>SHA256.HashData(System.Text.Encoding.ASCII.GetBytes(token));

    public Grant? Login(string login,string pass)
    {
        if(string.IsNullOrWhiteSpace(login)||login.Length>64||string.IsNullOrEmpty(pass)||pass.Length>128)return null;
        using var c=Open();
        long tg=0,locked=0;
        var salt=new byte[24];var saved=new byte[32];string name="",user="";
        using(var q=Command(c,"SELECT tg,first,login,salt,digest,locked_until FROM users WHERE login=$l",("$l",login.Trim())))
        using(var r=q.ExecuteReader())
        {
            if(r.Read())
            {
                tg=r.GetInt64(0);name=r.GetString(1);user=r.GetString(2);
                salt=(byte[])r[3];saved=(byte[])r[4];locked=r.GetInt64(5);
            }
        }
        bool ok=CryptographicOperations.FixedTimeEquals(Hash(pass,salt),saved);
        long now=Now;
        if(tg==0||locked>now)return null;
        using var tx=c.BeginTransaction();
        if(!ok)
        {
            Exec(c,tx,"""
                UPDATE users SET fails=CASE WHEN fails>=4 THEN 0 ELSE fails+1 END,
                  locked_until=CASE WHEN fails>=4 THEN $n+90 ELSE 0 END
                  WHERE tg=$i AND digest=$h AND locked_until<=$n
                """,("$n",now),("$i",tg),("$h",saved));
            tx.Commit();return null;
        }
        if(Exec(c,tx,"UPDATE users SET last_login=$n,fails=0,locked_until=0 WHERE tg=$i AND digest=$h AND locked_until<=$n",
            ("$n",now),("$i",tg),("$h",saved))!=1)return null;
        string token=RandomNumberGenerator.GetHexString(64);
        long expires=now+30L*86400;
        Exec(c,tx,"DELETE FROM sessions WHERE member=$i OR expires<=$n",("$i",tg),("$n",now));
        Exec(c,tx,"INSERT INTO sessions(digest,member,expires) VALUES($d,$i,$e)",
            ("$d",Fingerprint(token)),("$i",tg),("$e",expires));
        tx.Commit();return new(new(tg,user,name,expires),token);
    }
    public Account? Verify(string? token)
    {
        if(token is not {Length:64} || !token.All(char.IsAsciiHexDigit))return null;
        using var c=Open();
        using var q=Command(c,"""
            SELECT tg,login,first,expires FROM sessions INNER JOIN users ON sessions.member=users.tg
             WHERE sessions.digest=$d AND expires>$n
            """,("$d",Fingerprint(token)),("$n",Now));
        using var r=q.ExecuteReader();
        return r.Read()?new(r.GetInt64(0),r.GetString(1),r.GetString(2),r.GetInt64(3)):null;
    }
    public void EndSession(string? token)
    {
        if(token is not {Length:64})return;
        using var c=Open();Exec(c,null,"DELETE FROM sessions WHERE digest=$d",("$d",Fingerprint(token)));
    }
}
