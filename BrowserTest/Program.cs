using Microsoft.Playwright;

using var playwright = await Playwright.CreateAsync();
await using var browser=await playwright.Chromium.LaunchAsync(new()
{
    Headless=true, Channel=args.Length==0?"chrome":args[0],
    ChromiumSandbox=true, Args=["--mute-audio"]
});
var page=await browser.NewPageAsync(new(){ViewportSize=new(){Width=980,Height=760}});
if(args.Contains("offline-pair"))
{
    await page.RouteAsync("**/*",route=>{
        var host=new Uri(route.Request.Url).Host;
        if(host is "soundcloud.com" or "api-v2.soundcloud.com")
            return route.AbortAsync("connectionrefused");
        return route.ContinueAsync();
    });
}
var hosts=new HashSet<string>();
page.Request+=(_,request)=>{
    var u=new Uri(request.Url);
    if(u.Scheme=="https" && hosts.Add(u.Host))Console.WriteLine("Used "+u.Host);
};
page.PageError+=(_,message)=>Console.WriteLine("Page error "+message[..Math.Min(message.Length,160)]);
page.RequestFailed+=(_,request)=>{
    if(Uri.TryCreate(request.Url, UriKind.Absolute, out var u))Console.WriteLine("Request failed "+u.Host+" "+request.Failure);
};
page.Response+=(_,response)=>{
    if (response.Request.ResourceType is "document" or "media" || response.Status>=400)
        Console.WriteLine($"{new Uri(response.Url).Host} {response.Request.ResourceType} {response.Status}");
};
var html=Environment.GetEnvironmentVariable("BLANK_MUSIC_TEST_FILE")??"Client/SoundCloud.html";
await page.GotoAsync(new Uri(Path.GetFullPath(html)).AbsoluteUri);
await page.Locator("#start").ClickAsync();
try
{
    await page.Locator("body:is([data-state=ready],[data-state=failed],[data-state=playing])").WaitForAsync(new(){Timeout=22000});
    Console.WriteLine(await page.InnerTextAsync("#status"));
    if(await page.GetAttributeAsync("body","data-state")=="ready")
        await page.Locator("#start").ClickAsync();
    await page.Locator("body:is([data-state=passed],[data-state=failed])").WaitForAsync(new(){Timeout=18000});
}
catch(TimeoutException){Console.WriteLine("Timeout");}
Console.WriteLine(await page.InnerTextAsync("#status"));
await page.ScreenshotAsync(new(){Path="BrowserTest/playback-"+string.Join("-",args)+".png"});
return await page.GetAttributeAsync("body","data-state")=="passed"?0:1;
