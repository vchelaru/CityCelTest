using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using CityCelTest;
using MonoGame.Runtime.Browser.WebGL2;

[assembly: SupportedOSPlatform("browser")]

// The page's host has put the published Content folder into the browser's file system by now. Content/City is the folder with city.txt.
Directory.SetCurrentDirectory("/Content/City");
// index.html?--bench measures as on the desktop. Several arguments: ?--bench&--hour&17:45
string query = JSHost.GlobalThis.GetPropertyAsJSObject("location")?.GetPropertyAsString("search") ?? "";
await BrowserGame.RunAsync(new CityGame(query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)));
