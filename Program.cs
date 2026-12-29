using CityCelTest;
using Microsoft.Xna.Framework;

// --pair: the first test, one car and one building. Otherwise the city.
bool pair = args.Contains("--pair"), hidden = args.Contains("--shots") || args.Contains("--bench") || args.Contains("--night-bench") || args.Contains("--night-drive") || args.Contains("--drive") || args.Contains("--cross") || args.Contains("--map") || args.Contains("--follow");
if (hidden) Hidden.Prepare();
using Game game = pair ? new CelGame(args) : new CityGame(args);
if (hidden) Hidden.Run(game, () => game is CelGame { Done: true } or CityGame { Done: true });
else game.Run();
