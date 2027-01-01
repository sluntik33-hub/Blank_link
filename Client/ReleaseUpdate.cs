using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;

namespace BlankLink.Client;

internal sealed record ReleaseInfo(string Version, string ZipHash, string ExeHash, string Signature)
{
    internal const string PublicKey="MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEPka+CsUK7NfYxHGTsLPyk7CpkALeiINomBOGdy/iBiXIfliI/gHjn0L4EgM6OOzBWM7vNLJvYHgFpfHHBdZqoA==";
    internal bool Trusted()
    {
        if(!System.Version.TryParse(Version,out var v) || v.Build<0 || v.Revision!=-1 || v.ToString(3)!=Version ||
           ZipHash is not {Length:64} || ExeHash is not {Length:64} ||
           !ZipHash.All(char.IsAsciiHexDigit) || !ExeHash.All(char.IsAsciiHexDigit) || Signature is not {Length:88})return false;
        using var verifier=ECDsa.Create();
        verifier.ImportSubjectPublicKeyInfo(Convert.FromBase64String(PublicKey),out _);
        try{return verifier.VerifyData(Encoding.ASCII.GetBytes($"Blank_link update v1\n{Version}\n{ZipHash}\n{ExeHash}"),
            Convert.FromBase64String(Signature),HashAlgorithmName.SHA256,DSASignatureFormat.IeeeP1363FixedFieldConcatenation);}
        catch(FormatException){return false;}
    }
}

internal static class ReleaseUpdate
{
    const string Releases="https://github.com/sluntik33-hub/Blank_link/releases";
    const int Limit=220*1024*1024;
    static readonly HttpClient Http=new(new HttpClientHandler{UseCookies=false}){Timeout=TimeSpan.FromMinutes(8)};
    internal static readonly Version Installed=typeof(ReleaseUpdate).Assembly.GetName().Version!;
    internal static async Task<ReleaseInfo> Latest()
    {
        using var ct=new CancellationTokenSource(TimeSpan.FromSeconds(5));
        using var response=await Http.GetAsync(Releases+"/latest/download/update-v1.json",HttpCompletionOption.ResponseHeadersRead,ct.Token);
        response.EnsureSuccessStatusCode();
        await response.Content.LoadIntoBufferAsync(8192).WaitAsync(ct.Token);
        var info=JsonSerializer.Deserialize<ReleaseInfo>(await response.Content.ReadAsByteArrayAsync(ct.Token));
        return info?.Trusted()==true?info:throw new InvalidDataException("Проверка подписи обновления не прошла.");
    }
    internal static bool Newer(ReleaseInfo info)=>new Version(info.Version)>Installed;

    const string Settings=@"Software\Rezon";
    internal static void RequestInstall()
    {
        using var key=Microsoft.Win32.Registry.CurrentUser.CreateSubKey(Settings);
        key.SetValue("UpdateRequested",DateTimeOffset.UtcNow.ToUnixTimeSeconds(),Microsoft.Win32.RegistryValueKind.QWord);
    }

    internal static bool TakeInstallRequest()
    {
        using var key=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(Settings,true);
        if(key?.GetValue("UpdateRequested") is not long timestamp)return false;
        key.DeleteValue("UpdateRequested",false);
        return DateTimeOffset.UtcNow.ToUnixTimeSeconds()-timestamp is >=0 and <120;
    }
    internal static async Task<bool> OfferAtStartup()
    {
        ReleaseInfo release;
        try{release=await Latest();}catch(Exception ex){MessageBox.Show(ClientError.Describe(ex,update:true),"Не удалось получить обновление");return false;}
        if(!Newer(release))return false;

        using var cancel=new CancellationTokenSource();
        var progress=new DownloadWindow();
        progress.Closed+=(_,_)=>cancel.Cancel();
        progress.Show();
        string? staged=null;
        try
        {
            string helper=await Stage(release,new Progress<(long,long?)>(progress.Update),cancel.Token);
            staged=Path.GetDirectoryName(helper);
            await progress.Complete(cancel.Token);
            cancel.Token.ThrowIfCancellationRequested();
            using var child=await Task.Run(()=>StartVerified(helper,release.ExeHash,"--apply-release",Environment.ProcessPath!,cancel.Token),cancel.Token);
            staged=null; // The restarted client now owns cleanup.
            return true;
        }
        catch(OperationCanceledException){return false;}
        catch(Exception ex){MessageBox.Show(ClientError.Describe(ex,update:true),"Не удалось обновить Blank_link");return false;}
        finally
        {
            progress.Close();
            if(staged is not null)await CleanStage(staged);
        }
    }

    internal static async Task<string> Stage(ReleaseInfo info,IProgress<(long,long?)> progress,CancellationToken ct)
    {
        if(!info.Trusted())throw new InvalidDataException("Проверка подписи обновления не прошла.");
        var dir=Directory.CreateTempSubdirectory("BlankLinkUpdate-");
        string zip=Path.Combine(dir.FullName,"release.zip"), exe=Path.Combine(dir.FullName,"Blank_link.exe");
        try{
            var version=new Version(info.Version);
            string assetVersion=version.Build==0?version.ToString(2):info.Version;
            using var response=await Http.GetAsync($"{Releases}/download/v{info.Version}/Blank_link-{assetVersion}-win-x64.zip",HttpCompletionOption.ResponseHeadersRead,ct);
            response.EnsureSuccessStatusCode();
            if(response.Content.Headers.ContentLength>Limit)throw new InvalidDataException("Архив слишком большой.");
            using(var output=new FileStream(zip,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            using(var input=await response.Content.ReadAsStreamAsync(ct)){
                byte[] buffer=new byte[81920];int n;long next=0;
                while((n=await input.ReadAsync(buffer,ct))>0){
                    if(output.Length+n>Limit)throw new InvalidDataException("Архив слишком большой.");
                    await output.WriteAsync(buffer.AsMemory(0,n),ct);
                    if(output.Length>=next){progress.Report((output.Length,response.Content.Headers.ContentLength));next=output.Length+1048576;}
                }
                // The exact length is now known, including for a chunked response.
                // Only Complete() after verification may display 100%.
                progress.Report((output.Length,output.Length));
            }
            await Task.Run(()=>{
                VerifyFile(zip,info.ZipHash);
                using var archive=ZipFile.OpenRead(zip);
                var entry=archive.GetEntry("Blank_link/Blank_link.exe")??throw new InvalidDataException("EXE отсутствует.");
                if(entry.Length is <=0 or >Limit)throw new InvalidDataException("Недопустимый размер EXE.");
                entry.ExtractToFile(exe);VerifyFile(exe,info.ExeHash);
            },ct);
            File.Delete(zip);
            await File.WriteAllTextAsync(Path.Combine(dir.FullName,"update-v1.json"),JsonSerializer.Serialize(info),ct);
            return exe;
        }
        catch {foreach(string path in new[]{zip,exe,Path.Combine(dir.FullName,"update-v1.json")})File.Delete(path);dir.Delete();throw;}
    }

    internal static void VerifyFile(string path,string hash)
    {
        using var f=File.OpenRead(path);
        VerifyStream(f,hash);
    }

    static void VerifyStream(Stream f,string hash)
    {
        if(!Convert.ToHexString(SHA256.HashData(f)).Equals(hash,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Контрольная сумма файла отличается.");
    }

    internal static Process StartVerified(string path,string hash,string command,string argument,CancellationToken ct)
    {
        // Keep the verified image read-only and deny replacement until Windows
        // has opened it, including after the progress animation and file swap.
        using var image=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        VerifyStream(image,hash);
        ct.ThrowIfCancellationRequested();
        var start=new ProcessStartInfo(path){UseShellExecute=false};
        start.ArgumentList.Add(command);
        start.ArgumentList.Add(argument);
        return Process.Start(start)??throw new IOException("Не удалось открыть приложение.");
    }

    internal static async Task Apply(string path)
    {
        string self=Environment.ProcessPath!;
        string folder=Path.GetDirectoryName(self)!;
        string manifest=Path.Combine(folder,"update-v1.json");
        ReleaseInfo? info;
        using(var input=File.OpenRead(manifest))
        {
            if(input.Length is <=0 or >8192)throw new InvalidDataException("Недопустимый размер манифеста.");
            info=await JsonSerializer.DeserializeAsync<ReleaseInfo>(input);
        }
        if(info?.Trusted()!=true || Installed.ToString(3)!=info.Version)throw new InvalidDataException("Некорректный выпуск.");
        path=Path.GetFullPath(path);
        await InstallVerified(info,self,path);
        using var app=StartVerified(path,info.ExeHash,"--updated",folder,CancellationToken.None);
    }

    internal static async Task InstallVerified(ReleaseInfo info,string self,string path)
    {
        if(!info.Trusted())throw new InvalidDataException("Проверка подписи обновления не прошла.");
        var old=FileVersionInfo.GetVersionInfo(path);
        if(old.ProductName!="Blank_link" || new Version(old.FileMajorPart,old.FileMinorPart,old.FileBuildPart)>=new Version(info.Version))
            throw new InvalidDataException("По указанному пути уже установлена эта или более новая версия.");
        string tmp=path+"."+Guid.NewGuid().ToString("N")+".new";
        try
        {
            File.Copy(self,tmp);VerifyFile(tmp,info.ExeHash);
            for(int i=0;;i++){
                try{File.Replace(tmp,path,null);break;}
                catch(IOException) when(i<40){await Task.Delay(250);}
            }
        }
        finally{File.Delete(tmp);}
    }

    internal static async Task CleanStage(string folder)
    {
        folder=Path.GetFullPath(folder);
        if(!string.Equals(Path.GetDirectoryName(folder)?.TrimEnd('\\'),Path.GetTempPath().TrimEnd('\\'),StringComparison.OrdinalIgnoreCase) ||
            !Path.GetFileName(folder).StartsWith("BlankLinkUpdate-",StringComparison.Ordinal) ||
            !Directory.Exists(folder) || (File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0)return;
        for(int i=0;i<20;i++)try{
            File.Delete(Path.Combine(folder,"Blank_link.exe"));File.Delete(Path.Combine(folder,"update-v1.json"));Directory.Delete(folder);return;
        }catch(IOException){await Task.Delay(200);}catch(UnauthorizedAccessException){return;}
    }
}
