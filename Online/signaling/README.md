# Signaling for games over the internet

`citycel.php` lets two copies of the game find each other. It passes two short texts between them and never anything of a game.

1. Upload `citycel.php`, this one file, into any folder of a website that has HTTPS and PHP 8.0 or later. It writes `citycel-state.php` beside itself, so the folder must let PHP write.
2. Open its address in a browser, for example `https://example.com/play/citycel.php`. It shows `citycel signaling 1`.
3. Check it from the folder of the game. It takes under a minute, closes what it opened, and ends with `72 of 72 checks are fine`:

   ```
   python Tests/signaling_check.py https://example.com/play/citycel.php
   ```

4. Tell us the address. It goes into `Signal.Url` in `Online/Signal.cs`.

To remove it, delete both files.
