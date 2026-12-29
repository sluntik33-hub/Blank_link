using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace BlankLink.Access;

public static class Vault
{
    // One Windows user. Bound to a purpose so that a session cannot become a bot token.
    private static byte[] Label(string name)=>Encoding.UTF8.GetBytes("Blank_link:"+name+":v1");
    public static void Write(string file,string secret)
    {
        byte[] raw=Encoding.UTF8.GetBytes(secret);
        string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            var blob=ProtectedData.Protect(raw,Label(Path.GetFileName(file)),DataProtectionScope.CurrentUser);
            using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            { f.Write(blob); f.Flush(true); }
            File.Move(tmp,file,true);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(raw);
            if(File.Exists(tmp))File.Delete(tmp);
        }
    }
    public static string? Read(string file)
    {
        try
        {
            if(!File.Exists(file) || new FileInfo(file).Length>8192)return null;
            var raw=ProtectedData.Unprotect(File.ReadAllBytes(file),Label(Path.GetFileName(file)),DataProtectionScope.CurrentUser);
            try{return Encoding.UTF8.GetString(raw);}
            finally{CryptographicOperations.ZeroMemory(raw);}
        }
        catch(Exception e) when(e is IOException or CryptographicException or UnauthorizedAccessException)
        {return null;}
    }
}
