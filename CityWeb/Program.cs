using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using CityCelTest;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using MonoGame.Runtime.Browser.WebGL2;

[assembly: SupportedOSPlatform("browser")]

// The page's host has put the published Content folder into the browser's file system by now. Content/City is the folder with city.txt.
Directory.SetCurrentDirectory("/Content/City");
// NativeAOT makes no generic type from its name alone. These are the names in Hud.xnb, with the versions that its builder writes.
ContentTypeReaderManager.AddTypeCreator("Microsoft.Xna.Framework.Content.ListReader`1[[System.Char, System.Private.CoreLib, Version=8.0.0.0, Culture=neutral, PublicKeyToken=7cec85d7bea7798e]]", () => new ListReader<char>());
ContentTypeReaderManager.AddTypeCreator("Microsoft.Xna.Framework.Content.ListReader`1[[Microsoft.Xna.Framework.Rectangle, MonoGame.Framework, Version=3.8.7.0, Culture=neutral, PublicKeyToken=null]]", () => new ListReader<Rectangle>());
ContentTypeReaderManager.AddTypeCreator("Microsoft.Xna.Framework.Content.ListReader`1[[Microsoft.Xna.Framework.Vector3, MonoGame.Framework, Version=3.8.7.0, Culture=neutral, PublicKeyToken=null]]", () => new ListReader<Vector3>());
// index.html?--bench measures as on the desktop. Several arguments: ?--bench&--hour&17:45
string query = JSHost.GlobalThis.GetPropertyAsJSObject("location")?.GetPropertyAsString("search") ?? "";
// for check.mjs: the city is there, how much of it is loaded, and the car shows a hit
var page = JSHost.GlobalThis.GetPropertyAsJSObject("document")!.GetPropertyAsJSObject("documentElement")!.GetPropertyAsJSObject("dataset")!;
var asked = query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries);
string? signal = PageNet.Named(asked);
if (signal != null) { int at = Array.IndexOf(asked, "--signal"); asked = [.. asked[..at], .. asked[(at + 2)..]]; }     // it says nothing about how the game begins: the title screen comes as without it
var game = new CityGame(asked) { Page = PageNet.Here, SignalUrl = signal, RowMarked = row => page.SetProperty("marked", row), Loaded = () => page.SetProperty("state", "running"), Loads = percent => page.SetProperty("loading", (double)percent), Dented = condition => page.SetProperty("condition", (double)condition) };
// A frame that took a second or more says in the console where its time went. For one that never comes back, index.html reads from the game's memory which frame it is and what it had finished.
(SlowFrames.Tells, SlowFrames.TellsFrom) = (Console.WriteLine, 1000);
CityGen.Beside.Tells = Console.WriteLine;                            // and a wait inside one frame says after three seconds what it waits for
page.SetProperty("frameAt", (double)SlowFrames.At);
page.SetProperty("frameParts", string.Join(',', Enum.GetNames<FramePart>()).ToLowerInvariant());
try { await BrowserGame.RunAsync(game); }
catch (Exception e) { Console.Error.WriteLine(e); throw; }          // NativeAOT gives the page no message
