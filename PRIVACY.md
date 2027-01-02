# Privacy notice

*Last updated: January 1, 2027.*

Stream Studio runs on your own PC. **You choose which streaming services to connect and whether to use a cloud library.** This page says what Stream Studio keeps on your PC, who it talks to, and how to remove it all.

StorageBuddy is a separate app in this repository for Windows and Android. It connects directly to the Azure Blob container you configure; see [StorageBuddy](docs/storage-buddy/README.md#privacy-and-security). It does not read Stream Studio's settings or files unless you explicitly choose those files in its upload picker.

## The short version

- No Stream Studio account is needed to run the desktop app. No ads, tracking, analytics or automatic crash reports.
- Installed Stream Studio checks GitHub's public release feed when it opens and once a day when it isn't live, downloads a newer stable update package, and waits for you to restart before installing it. You can turn this off in **Settings → App**. Portable and development copies don't check for updates.
- By default, saved files stay on your PC. If you set up a cloud library, **Send my files** scans Stream Studio's recording, clip, sound and artwork folders and uploads every eligible file that still needs to be sent. You don't pick individual files (see [Who Stream Studio talks to](#who-stream-studio-talks-to)). Sounds and pictures in a format the library doesn't keep (WAV and Ogg sounds, WebP pictures) are converted to MP3, PNG or GIF on your PC first, and your originals are never changed. WebM stickers aren't sent at all: they stay on your PC. Nothing is sent while you stream or record. The **Cloud files** page lists what your library holds, and **Clear videos…** can remove your videos from your library; neither ever deletes a file on your PC.
- If you turn on Makeup and touch-up, your camera's picture is looked at on your PC to find where faces are. It never works out who anyone is, and nothing about your face or your picture is saved or sent anywhere.
- Network features contact the services listed [below](#who-stream-studio-talks-to), including the platforms you connect, tool and model download hosts, and your cloud library if you set one up.
- It never sells or shares your information.

## What's saved on your PC

| Where | What's in it |
|---|---|
| `%APPDATA%\StreamStudio` | Your settings, scenes, alert settings, the makeup looks you save, and the sounds and pictures you add. A BrandForge v1 kit import keeps only its name and normalized colour and type tokens in `studio.json`; its uploaded logo and other generated assets are discarded. `shallot.json` keeps the private News rundown, teleprompter scripts and recorded-take links. Those scripts are never put in the browser overlay or sent to a streaming platform; News sends only the network bug, lower third and ticker fields (with the slogan, and the theme's colours and lettering) when you take graphics. Also `secrets.dat`: your stream keys, your OBS password, your private publish key, your Twitch, Kick, YouTube and cloud-library sign-ins, and your Kick relay credentials, **encrypted with Windows so only your Windows account can read them**. If you bring settings from another PC, this PC's earlier settings and keys are kept in `settings-backups` (the newest 3 times). The video editor keeps its projects, and the speech model if you've used auto-captions, in the `reelforge` folder inside it. Kept when you update or uninstall. |
| `%LOCALAPPDATA%\StreamStudioData` | The downloaded streaming tools and video engine, caches, logs, and the temporary copies made when a file is converted before it's sent to your cloud library (deleted once sent). Keys are masked in logs. Removed when you uninstall. |
| `%LOCALAPPDATA%\StreamStudio` | The app itself and Velopack's downloaded update packages. |
| `%LOCALAPPDATA%\velopack` | Velopack's installer/update log. |

Logs and **Copy diagnostics** reports stay on your PC. Copy diagnostics only copies a report to your clipboard; where you paste it is up to you. Your camera and microphone are only used for the picture and sound you choose to put on your stream, and for the sound recorder while its window is open. If you turn on [Makeup and touch-up](#makeup-and-touch-up), your camera's picture is also looked at on this PC to find faces. Nothing you record goes online unless you set up the cloud library and send it.

### Problem reports

If Stream Studio or its video engine stops unexpectedly, it saves a short **problem report** as a text file in `logs\crashes`, inside `%LOCALAPPDATA%\StreamStudioData`. It holds the error and where in the app it happened, the last 200 lines of the log, the app and Windows versions, and whether the built-in video engine was in use. Keys are masked, and alert names and messages, chat text and anything your camera saw are never in it. The video engine's own last words (its messages, not your pictures) and the page's own errors can be in one too. The report also names your graphics card(s) (looked up once when the app starts). Reports and log files, including the video engine's own logs, are kept for the number of days you pick in **Settings**, **Help**, **Problems and logs** (7, 14 or 30), and at most the newest 20 reports are kept. You can switch reports off there. If Stream Studio can't start at all, it still saves a report in `logs\crashes`. If that happens before your settings have loaded, the report is saved even when reports are switched off; once they've loaded, the switch applies. You can delete it from the same card when Stream Studio starts again. When a script on a page fails, the log gets only the kind of problem, the file name, the position and a short message, never the page's links or anything typed or shown. **Copy help info** puts a short summary (versions and recent log lines, keys masked) on your clipboard only when you press it. **Save a problem report** in the same card writes a zip, only where you pick, only when you press it. The zip holds just four things: the notes in `logs\crashes`, the app's logs, the video engine's logs and crash files, and the same help info text, limited to the days you chose to keep (newest first, at most 20 MB of text; if there's more, older files are left out and a small note in the zip says how many). Every line is masked again as it goes in. Your full settings file, unmasked keys, scenes, pictures, videos and News scripts are never in it; the help info may contain selected settings and your configured destinations' server URLs, so review it before sharing. The **Write extra detail** switch in the same card adds more steps to the logs (still masked, still only on this PC). Nothing is sent: a report is only read if you open it and share it yourself.

When you press **Not now** on the note about a camera added twice, Stream Studio saves which camera that was in your settings, so the note doesn't come back.

The list of changes you can undo is kept in memory only and is never written to disk. A sound or picture you delete stays on disk until nothing, including Undo, could bring it back; anything left over when Stream Studio closes is cleaned up the next time it starts. A recording you delete from My recordings is moved into a `trash` folder inside the recordings folder, and removed for good once Undo could no longer bring it back, or at the next start. A clip you delete from the stream-recording controls is moved into a hidden `.trash` folder inside the clips folder and kept the same way.

To tell you that the last time ended unexpectedly, Stream Studio keeps a tiny file named `session.marker` (just the time it started) in `%LOCALAPPDATA%\StreamStudioData` while it runs and deletes it when it closes normally.

## Who Stream Studio talks to

| Who | When | What they get |
|---|---|---|
| **The platforms you stream to** (Twitch, YouTube, Kick, TikTok, or a server you choose) | While you're live | Your video and sound, and your stream key for that platform. That platform's own privacy policy covers what it does next. |
| **Twitch's sign-in and API** (`id.twitch.tv`, `api.twitch.tv`) | Only after you connect Twitch | See [Connecting Twitch](#connecting-twitch). |
| **Twitch's alerts server** (`eventsub.wss.twitch.tv`) | Only while your alerts are listening | A request for your own channel's alerts. Twitch sends the alerts back. |
| **Twitch chat** (`irc-ws.chat.twitch.tv`) and Twitch's emote pictures (`static-cdn.jtvnw.net`) | Only once you've typed your Twitch channel name, and only while a chat view is showing | Your channel name, to read its chat. This is anonymous and read-only: there's no sign-in, Stream Studio joins as a random guest, and it can't post. |
| **Kick sign-in and API** (`id.kick.com`, `api.kick.com`) | Only when you connect Kick or use its channel controls | Your app credentials and sign-in go to Kick. Stream Studio reads your account name, stream status and viewer count, and changes your title or category only when you ask. It stores the credentials and sign-in encrypted on your PC. |
| **Google sign-in and YouTube API** (`accounts.google.com`, `oauth2.googleapis.com`, `www.googleapis.com`) | When you connect YouTube, use its broadcast controls, or show chat | Google receives your app credentials and sign-in. Stream Studio requests permission to manage your YouTube account, including videos. It reads your channel name, broadcasts, viewer count and chat, and changes the selected broadcast's title only when you ask. The credentials and sign-in are encrypted on your PC. |
| **Your Kick chat relay and Azure SignalR** | Only after you configure the relay and while chat is being read | Your relay receives its pairing key and provides a connection to Azure SignalR. Kick sends your channel's chat through the relay to Stream Studio. The relay is operated separately; its operator and Azure can process those messages. The pairing key is encrypted on your PC. Chat is read-only. |
| **GitHub** | When the installed app checks for a newer stable release (when it opens and once a day when it isn't live, unless automatic updates are off), when it downloads that update, and when you install the streaming tools or video engine | The request for Stream Studio's public release feed and update package, or for the requested tool. GitHub can see your PC's internet address, like any download. No settings, scenes, recordings or account details are sent. The update package must match the fingerprint in the release feed; tool files are checked against known SHA-256 fingerprints before use. |
| **Hugging Face** (`huggingface.co`) | Only the first time you use the video editor's **Auto captions** with each of its two speech models | The download request for that model. Hugging Face can see your PC's internet address, like any download. The model is then kept on your PC so it isn't downloaded again. The editor asks for the one version of each model it was tested with, and the speech engine itself comes with the editor. |
| **A site you paste a link from** (YouTube, TikTok, Instagram or another site) | Only if you paste a link to a video into the video editor | Whatever a web page normally gets when it's opened, like your PC's internet address. That site's own privacy policy covers what it does next. |
| **Your cloud library** (the address you enter, Microsoft sign-in at `login.microsoftonline.com`, and your own Azure storage at `*.blob.core.windows.net`) | Only if you set up the cloud library and press **Send my files**, **Bring files back**, **Resync videos**, **Clear videos…**, **Remove and resync**, **Save my settings to the library**, **Look for saved settings** or **Bring these settings here**, or while the **Cloud library** page quietly restores a saved sign-in or the **Cloud files** page is open and you're signed in (it asks your library for its list every few seconds) | Microsoft receives your sign-in. Your library receives your account's ID and the files you send: finished recordings and clips, sounds and artwork, with their names and sizes. Files in another format are converted on your PC first, so the library receives the converted copy. The library checks each file's type and size, and only your own account can use it. When the **Cloud files** page is open, your library tells Stream Studio what it holds (each file's name, type, size and date). **Clear videos…** asks your library to remove the videos you choose from it. *Experimental:* **Save my settings to the library** sends one file holding your settings, scenes, sounds, pictures, My recordings, stream keys and Twitch, Kick and YouTube sign-ins. It's locked on your PC with a password you choose (AES-256), so your library and Azure only ever hold scrambled bytes; without the password nobody, including you, can open it. Your cloud library sign-in, your private publish key and this PC's OBS backup are never in it. Bringing it to another PC unlocks it there with the password and encrypts the keys for that PC's Windows account straight away. The Microsoft sign-in cache is encrypted in `secrets.dat` for your Windows account, survives app restarts and can renew without another sign-in window until Microsoft requires approval again. **Sign out** or **Remove library** deletes it from this PC. A file the library turns down stays on your PC and is never deleted. Nothing is sent automatically, and nothing is sent or brought back while you stream or record. |
| **Web pages in your scenes**, like a Streamlabs alerts widget | Only if you add one | Whatever a web page normally gets when it's opened. Those sites have their own privacy policies. |

Like any program that uses the internet, each of these services can see your PC's internet address.

## Connecting Twitch

**What you approve.** When you press **Connect Twitch**, Stream Studio shows a code and you approve it on Twitch's own website. Stream Studio never sees your Twitch password. Twitch shows you the exact permissions before you approve:

- **Always:** manage your broadcast settings, so Stream Studio can change your stream title when you press **Update title**.
- **Only if you turn the matching alert on:** see your followers, subscriptions, Bits, channel point rewards, hype trains or charity activity. Raid alerts need no permission.

**What Stream Studio does with it:**

- Reads your Twitch account's ID number and your channel's name when you connect, so it knows which channel is yours.
- Reads your viewer count about once a minute while you're live, and reads and changes your stream title (only when you press **Update title**).
- Listens for your own channel's alerts, shows them on your stream and plays the sound you picked. The names and messages in an alert are only used to draw that alert. They're held in memory, never saved to a file and never written to a log.
- It never reads your email, posts to your chat, or touches anyone else's channel.

**What it keeps.** Your Twitch app's Client ID (public, like a name tag), your account's ID number and your channel's name are saved in `settings.json`. Your sign-in is saved in `secrets.dat`, encrypted as described above.

**Who else gets it.** Nobody. Your sign-in goes from Twitch straight to your PC and is only ever sent back to Twitch. The person who registered Stream Studio's Twitch app doesn't receive it or any of your data. It works the same if you use [an app of your own](MANUAL.md#use-your-own-twitch-app-advanced).

**How long it's kept, and how to stop.** Until you press **Disconnect Twitch**. That deletes your sign-in, your account's ID number and your channel's name from your PC, and asks Twitch to cancel the sign-in. You can also remove Stream Studio under **Connections** in your Twitch settings; the sign-in then stops working and Stream Studio asks you to connect again. Twitch's own [privacy notice](https://www.twitch.tv/p/legal/privacy-notice/) covers what Twitch keeps.

## Makeup and touch-up

If you turn on **Makeup and touch-up** for a camera, Stream Studio looks at that camera's picture on your PC to find where faces are, so it knows where to draw.

- **Where, never who.** It only works out where a face is. It never tries to work out whose it is, and it doesn't save or send your picture or anything about a face.
- **Nothing is downloaded or sent.** The files it uses to find faces come with Stream Studio, and it makes no internet connection for them.
- **What's kept.** Only the look you chose (its colours and strengths): with your scenes, and in `face-looks.json` inside `%APPDATA%\StreamStudio` if you save it under **My looks**. A look you save to a file holds just those settings. The video engine's log only says when it started finding faces, how long that took and when something went wrong, never anything your camera saw.
- **About the software that finds faces.** It's an open-source library from Microsoft that can report how it is used. Stream Studio switches that off as early as it can. A few small start-up notes about the library itself (no pictures, faces or positions) can still reach Windows' own diagnostic events, and what Windows does with those follows your Windows privacy settings (Settings → Privacy & security → Diagnostics & feedback).

## Your choices

- **Stop Twitch:** press **Disconnect Twitch**.
- **Stop alerts listening:** turn your alerts off. Stream Studio closes its connection to Twitch's alerts server.
- **Stop finding faces:** turn **Makeup and touch-up** off for a camera, under **Effects** or with its **Makeup** switch on the Go Live and Record pages. Once it's off, Stream Studio doesn't look at that camera's picture for faces.
- **Stop automatic app checks:** turn off **Download app updates automatically** in **Settings → App**. You can still choose **Check now** there.
- **Remove everything:** uninstall Stream Studio, then delete the `%APPDATA%\StreamStudio` folder (Windows keeps it so a reinstall still has your scenes). If someone may have seen a stream key, make a new one on that platform's website.

## Questions, and changes to this notice

Questions or requests about your information are welcome in this project's **Issues** on GitHub. Please never put a stream key, a sign-in or any other secret in an issue. For a security problem, see [SECURITY.md](SECURITY.md) and report it privately instead.

This notice is part of Stream Studio's source code, so its whole history is public. When it changes in a way that matters, the README's "What's new" says so.
