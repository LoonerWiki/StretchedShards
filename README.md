# Stretched Shards 1.0.0

If you enjoy what you see here and would like to support me, you can use these links to donate to me: [Ko-fi](https://ko-fi.com/lnrwk), [Buy Me a Coffee](https://buymeacoffee.com/loonerwikif), or [PayPal](https://paypal.me/loonerwikisupport). Thank you for your consideration, and I do hope you enjoy what I did.

<p align="center">
  <img src="Wiki%20tan%20Money.webp" alt="Wiki-tan with money" width="256">
</p>

**Contact LoonerWiki:** [GitHub](https://github.com/LoonerWiki) · [X](https://x.com/loonerwiki) · [Bluesky](https://bsky.app/profile/loonerwiki.bsky.social) · [Telegram channel](https://t.me/loonerwiki) · Discord: `loonerwiki`

Once a balloon reaches **90% fill**, its rubber shards will be **1.5× as long and wide** when it pops. Pump until it bursts, or let air out and pop it with a needle. Even a fully deflated balloon remembers the stretch when you refill it. Each tied balloon keeps its own history, and every fresh balloon starts unstretched.

## Try it

1. Open **Options → Balloon → Pop Effects**. Turn on **Rubber**. **Slow-Mo** makes it easier to watch the pieces fall.
2. Inflate a **Round** balloon halfway. Select **Tab → Needle** and pop it.
3. Inflate a fresh one a little past 90%. Hold **Q** to let it down to half full, then pop it with the needle. Look for larger pieces next to the first set.

The plugin checks the fill value behind the gauge. The moving needle can lag or bounce. The size increase applies once per balloon, even if you cross 90% many times. The game still makes 28 pieces and handles their motion and cleanup.

**Printed Shreds** is optional. With version 1.0.0 installed, printed pieces grow with the plain ones. Pin Leaks still handles punctures on inflatables. The plugin leaves popping rules, confetti and other effects alone.

## Adjust the size

Close the game and edit `BepInEx/config/local.balloonpump.stretchedshards.cfg`. Set `SizeMultiplier` between `1` and `3`. The default is `1.5`. Try `1.25` for a subtler effect or `2` to double both dimensions. `1` restores the original size.

## Install or remove

With the game closed, copy `StretchedShards.dll` into `BepInEx/plugins/` and start the modded launcher. The plugin creates its settings file on first launch. To uninstall, close the game and remove that DLL.

Tested on Balloon Pump Simulator for Linux x86-64, Unity 6000.5.4f1 (Mono), with BepInEx 5.4.23.6.
