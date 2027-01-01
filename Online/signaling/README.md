# Signaling for games over the internet

`citycel.php` lets two copies of the game find each other. It passes two short texts between them and never anything of a game.

1. Upload `citycel.php`, this one file, so that its address is the one in `Signal.Url` (`Online/Signal.cs`). It needs HTTPS and PHP 8.0 or later, and writes `citycel-state.php` beside itself, so the folder must let PHP write.
2. Open that address in a browser. It shows `citycel signaling 1`.
3. Check it from the folder of the game. It takes under a minute, closes what it opened, and ends with `72 of 72 checks are fine`:

   ```
   python Tests/signaling_check.py https://flatredballstudios.com/citycel/citycel.php
   ```

4. Tell us that it is there.

To remove it, delete both files.
