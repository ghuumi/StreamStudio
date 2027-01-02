# Stream Studio manual

[Project overview](README.md) · [Visual guide to the repository](docs/repository-guide.md)

Stream Studio is a Windows app for streamers. You run your whole stream from it: switch scenes, add
your camera, capture card, screen, a window or a game, move things around on a live picture of what
viewers see, add effects like a green screen or makeup and touch-up, set your sound and choose your stream quality. OBS's
video engine is built in, so you don't need OBS or Streamlabs installed or open, and Stream Studio can
copy your scenes and widgets from both. (If you'd rather keep using your own OBS, Stream Studio can
drive that instead.) Stream Studio sends your stream to Twitch, TikTok, YouTube, Kick and up to two
custom RTMP/RTMPS platforms at the same time. It shows your chat while you're live, with the logo of
the platform each message came from, and it adds on-stream tools: soundboards, stickers, goals,
timers, text and banners, Starting soon/BRB/Ending screens, a chat overlay and sound alerts for Twitch
follows, subs, cheers and raids. When you need a new sound, you can record it in the app, from your
microphone, your speakers or both, and every recording is kept in one place, **My recordings**, to use
again anywhere you add a sound.

Stream Studio is free software under the [GNU General Public License, version 3 or later](LICENSE). The
[privacy notice](PRIVACY.md) says what it sends and where, [SECURITY.md](SECURITY.md) says how to report a
security problem, and [CONTRIBUTING.md](CONTRIBUTING.md) says how to help.

- [What's new in 0.14.0](#whats-new-in-0140)
- [What's new in 0.13.0](#whats-new-in-0130)
- [What's new in 0.12.0](#whats-new-in-0120)
- [What's new in 0.11.1](#whats-new-in-0111)
- [What's new in 0.11.0](#whats-new-in-0110)
- [What's new in 0.10.0](#whats-new-in-0100)
- [What's new in 0.9.0](#whats-new-in-090)
- [What's new in 0.8.0](#whats-new-in-080)
- [What's new in 0.7.0](#whats-new-in-070)
- [What's new in 0.6.0](#whats-new-in-060)
- [What's new in 0.5.0](#whats-new-in-050)
- [What's new in 0.4.0](#whats-new-in-040)
- [Install](#install)
- [First run](#first-run)
- [Closing Stream Studio](#closing-stream-studio)
- [Going live on Twitch and TikTok](#going-live-on-twitch-and-tiktok)
- [Your viewers and stream title](#your-viewers-and-stream-title)
- [Studio: change what viewers see](#studio-change-what-viewers-see)
- [Camera window: share your camera with TikTok LIVE Studio](#camera-window-share-your-camera-with-tiktok-live-studio)
- [News: produce a news broadcast](#news-produce-a-news-broadcast)
- [Chat](#chat)
- [Sound](#sound)
- [Stream quality](#stream-quality)
- [Shortcuts and Stream Deck](#shortcuts-and-stream-deck)
- [The video engine](#the-video-engine)
- [My own OBS (advanced)](#my-own-obs-advanced)
- [Stream tools](#stream-tools)
- [How Stream Studio keeps your keys safe](#how-stream-studio-keeps-your-keys-safe)
- [Your data and privacy](#your-data-and-privacy)
- [Troubleshooting](#troubleshooting)
- [For developers](#for-developers)

## What's new in 0.14.0

My recordings: every sound you record is now kept in one place, and every **Record** button has a **My
recordings** button beside it, so a sound you recorded for one page can be used on any other. See
[My recordings](#my-recordings).

- **One place for every recording.** When you press **Save sound** in the recorder, the sound is added where
  you clicked **Record**, as before, and a copy is kept in **My recordings**, whichever page you were on.
- **A My recordings button next to Record** in every place that takes a sound: **Add sounds** and **Replace
  file** on the Soundboard, each alert's sound on Alerts, a goal's sound on Goals, a timer's sound on Timers
  and a screen's music on Screens. It counts your recordings, like **My recordings (3)**.
- **Use any recording, anywhere.** Press **Use** and the recording is added exactly like a file from
  **Browse**. Where a place takes several sounds (**Add sounds** on the Soundboard), tick as many as you like
  and use them all at once.
- **Play, rename and delete.** **Play** lets you hear a recording first, **Rename** changes its name and
  **Delete** removes it, after asking. Each recording shows how long it is and how much room it takes, and the
  top of the list shows the total, so you can see what's using your drive. Stream Studio never deletes a
  recording by itself.
- **Bring in your soundboard's sounds.** **Import from soundboard** copies the sounds that are already on your
  soundboards, including any you recorded with 0.13.0, into My recordings under the names they have there.
  Press it as often as you like: a sound that's already in My recordings isn't added again, and one that
  can't be read is skipped and counted. Nothing is brought in until you press it.
- **Your soundboard works as it did in 0.13.0.** Nothing about your soundboards or the sounds on them
  changes: no file is moved, renamed or deleted, and importing only reads them. Only the soundboard is
  brought in. Sounds you added to Alerts, Goals, Timers or Screens, including ones you recorded with 0.13.0,
  aren't in My recordings, because Stream Studio can't tell them from the other files you added there.
- **Kept on your PC for good.** Recordings are in `%APPDATA%\StreamStudio\recordings`, which is kept when you
  update or uninstall and is never cleaned up for you. A minute of sound takes about 11 MB, so delete the ones
  you don't need if your drive is getting full. They never leave your PC.
- **A full drive doesn't lose your sound.** If a new recording can't be kept in My recordings, it's still
  added where you clicked **Record**, and a message says it wasn't kept.

## What's new in 0.13.0

Record a sound: wherever you can add a sound, a **Record** button now opens a small window that records your
microphone, your speakers or both, so you can make a sound without another program. See
[Record a sound](#record-a-sound).

- **A Record button next to Browse** in every place that takes a sound: **Add sounds** and **Replace file**
  on the Soundboard, each alert's sound on Alerts, a goal's sound on Goals, a timer's sound on Timers and a
  screen's music on Screens.
- **One small window for what you say and what you hear.** It stays on top, so you can keep your game or
  video up. It records your **microphone (input)** and your **speakers or headphones (output)** at the same
  time, so a sound from a video or a game and your voice over it can be one recording. Tick either one off, or
  pick other devices from the lists. A bar beside each one moves when it hears something, before you start.
- **Check it before you keep it.** After you stop, Stream Studio cuts the quiet at the start and the end, draws
  what you recorded and lets you drag **Start** and **End**, press **Play** and name it. Nothing is saved until
  you press **Save sound**, and **Record again** starts over.
- **It's added like a file from Browse.** The new sound shows up exactly where a file would: as a new button
  on the Soundboard, as an alert's sound, and so on.
- **Up to 1 minute**, saved as a normal sound file (WAV). If the sound would be too loud, the whole thing is
  turned down a little so it can't crackle. A quiet one is never turned up.
- **Private.** The microphone is only open while the recorder's window is, nothing is kept until you press
  **Save sound**, and the sound never leaves your PC. Viewers don't see the window either (see
  [Record a sound](#record-a-sound)).

Also in 0.13.0, to get Stream Studio ready for everyone to use:

- **Connect Twitch in one click.** Stream Studio now comes with its own Twitch app, so there's nothing to
  register or paste first: press **Connect Twitch** and approve the code. If you'd rather connect through a
  Twitch app of your own, **Advanced** on the Twitch page still lets you (see
  [Use your own Twitch app](#use-your-own-twitch-app-advanced)).
- **A plain-words privacy notice**, [PRIVACY.md](PRIVACY.md), also linked from the Twitch page: what's kept on
  your PC, who Stream Studio talks to, and how to remove it all.
- **A licence.** Stream Studio is free software under the GNU General Public License, version 3 or later.
  See [Licences](#licences).
- **Alerts tell you when they have no sound.** Stream Studio doesn't ship any alert sounds, so each kind is
  silent until you pick one, and its card now says so.
- **A note for games with anti-cheat**, under [Games](#games): some anti-cheat programs block capturing the
  game, and what to do instead.
- **Reporting a problem and helping.** [SECURITY.md](SECURITY.md) says how to report a security problem
  privately, and [CONTRIBUTING.md](CONTRIBUTING.md) says how to help.

## What's new in 0.12.0

Sound alerts: when someone follows, subscribes, gifts subs, cheers or raids on Twitch, Stream Studio plays
the sound you picked and can show a popup on stream. See [Alerts](#alerts).

- **A new Alerts page**, under **Stream tools**. Turn on **Play alerts**, then pick what each kind of alert
  does: a sound (one of your soundboard sounds, or a new file), its volume, whether a popup shows, the words
  on it (like **{name} just followed!**), an optional picture or GIF, and how many seconds it stays up.
- **Follows, new subs, resubs, gifted subs, cheers, raids, channel point rewards, hype trains and Twitch
  charity donations.** Each one can be on or off. Cheers, raids, gifted subs, resubs and donations can have
  a smallest amount, so only bigger ones play. Channel point rewards and charity donations start off.
- **Send test alert** on each kind shows and plays it with made-up details, so you can see and hear it
  without waiting for a real follower. It plays next, right after the alert on stream and its quiet second,
  ahead of any alerts waiting, and it works even when alerts are off or paused.
- **One alert at a time.** Alerts wait their turn, with a quiet second in between. **Skip this alert**,
  **Pause alerts** and **Clear waiting alerts** are on the page, and **Recent alerts** lists the latest ones
  with **Replay**.
- **Only while you're live**, unless you choose **Whenever Stream Studio is open**. Twitch doesn't replay
  what happened while Stream Studio wasn't listening.
- **Connect Twitch again once.** Twitch asks you to approve what the alerts you turned on need, like
  seeing your new followers. The Alerts page says what's missing and has a **Connect Twitch again** button.
  Your Twitch connection keeps working while you approve the new code. Raids need no extra permission.
- **Alert sounds follow On stream / Only me**, like your soundboard, and **Stop all sounds** stops them.
- **A flood of follows can't take over your stream**: after 15 follow alerts in a minute, the rest are
  skipped, and the page says how many.
- Tips through Streamlabs or StreamElements aren't Twitch events, so they aren't here. If you use their
  alerts too, turn those off, or viewers get every alert twice.

## What's new in 0.11.1

A small fix for PCs with antivirus software, such as Bitdefender.

- **Setting up the stream tools no longer fails because of your antivirus.** After Stream Studio tests a
  tool it just downloaded, some antivirus programs keep it open for a few seconds to scan it. Stream
  Studio used to give up right away and say "Stop the stream first, then click Repair." even though
  nothing was streaming. It now waits up to 10 seconds for the scan to finish, then carries on. If a
  file is still in use after that, you see the same message as before, and **Repair** works.
- Nothing else changed from 0.11.0.
## What's new in 0.11.0

See how many people are watching you on Twitch while you're live, and change your Twitch stream title from
Stream Studio. See [Your viewers and stream title](#your-viewers-and-stream-title).

- **Connect Twitch once.** Open **Twitch** in the menu, under **Setup**. Twitch asks every app to have its
  own Client ID, so the page walked you through registering Stream Studio on Twitch's developer site (since
  0.13.0, Stream Studio has its own Twitch app and you only register one if you want your own). Then you
  approve a code on Twitch, and the page says **Connected as** your channel's name.
- **Your viewer count while you're live**, like **37 viewers on Twitch**: on Go Live under your live
  status, under the live pill at the top of the sidebar on every page, and small at the top of the chat
  window over your game. Twitch updates it about once a minute. Right after you go live, it says
  **Starting…** until Twitch lists your stream. It's only for you: it's never on stream.
- **Change your stream title** in **Stream title** on Go Live. It shows your title on Twitch now, even when
  you aren't live. Type a new one (Twitch takes up to 140 characters) and click **Update title**, and it
  says **Updated on Twitch ✓**. The change shows on Twitch right away, whether you're live or not.
- **Kick works too** once you connect your own Kick developer app on the **Kick** page. YouTube and custom
  platforms aren't built yet, and TikTok doesn't let apps
  change your title or see your viewers. Go Live says so for each one you've turned on.
- **Your Twitch sign-in stays private.** It's encrypted on your PC like your stream keys, and never shown
  or written to a log. Stream Studio asks Twitch for one permission only, to manage your broadcast settings,
  and only uses it to change your title. Chat works as before, without signing in. **Disconnect Twitch** on
  the Twitch page deletes the sign-in.

## What's new in 0.10.0

Your soundboard in a small window over your game, and sound keys that work while you're live. See
[Soundboard over your game](#soundboard-over-your-game) and [Sound keys](#sound-keys).

- **Pop out your soundboard.** Click **Pop out** at the top of the **Soundboard** page, or right-click
  the Stream Studio icon next to the clock and choose **Pop out soundboard**. Your sound buttons open in
  a small window that stays on top of your game, each with its name, emoji, colour and key.
- **Clicking it doesn't take the keyboard from your game.** Click a sound in the middle of a fight and
  keep moving with your keyboard. Your game keeps the keyboard when the window opens or closes, when you
  click a sound, and when you move or resize it, even onto your other screen. It isn't on the taskbar or
  in Alt+Tab.
- **It plays like the Soundboard page.** A click plays the sound where **On stream** or **Only me** says,
  and the button lights up for a moment. **Stop all** stops every sound, and the buttons along the top
  switch between your boards.
- **Viewers don't see it.** Game capture and window capture never show it, and Stream Studio asks
  Windows to leave it out of captures of your whole screen and out of screenshots, like the chat window.
- **It remembers where you left it**: its spot, its size and the board it shows. If it was open when you
  quit Stream Studio, it opens in the same place next time. If that screen isn't there any more, it
  opens on your main screen.
- **Sound keys work while you're live.** A sound's own key (Soundboard → ✏️ Edit → **Sound shortcut**)
  now works while you're live, and for a minute after your stream stops in case it's only reconnecting.
  The rest of the time, Stream Studio lets go of those keys, so your game and other apps get them.
- **Test your keys.** To try your sound keys when you aren't live, click **Test keys** on the
  **Soundboard** page or in the pop-out. They work for 10 minutes (the time left shows), until you click
  **Stop test**, or until you close Stream Studio. Viewers can't hear them, because you aren't live. A
  test never starts by itself.
- **Pick keys your game doesn't use.** Ctrl+Alt and a number (like Ctrl+Alt+1) makes a good sound key.
  While your sound keys are on, your game doesn't get them, so the sound editor warns you about a key
  without Ctrl, Alt, Shift or Win.
- **Your other shortcuts work all the time**, as before: Mute mic, Stop all sounds, the chat window's
  Ctrl+Alt+C, and the keys for stickers, text, screens, scenes, Go live and Stop streaming.
- If a sound key can't be used when your keys switch on (another app has it), a Windows notification
  tells you once.

## What's new in 0.9.0

A chat window you can put over your game, like World of Warcraft. See
[Chat window over your game](#chat-window-over-your-game).

- **Pop out your chat.** Click **Open chat window** on the chat in Studio or on the **Chat overlay**
  page. Your Twitch chat opens in a small window that stays on top of your game, with the same
  messages, emotes, name colours and badges as the chat in Studio.
- **Clicks go through to your game.** While it's locked, only the chat shows, and your clicks and mouse
  wheel go straight through it to your game. It never takes the keyboard from your game, and it isn't on
  the taskbar or in Alt+Tab.
- **Ctrl+Alt+C unlocks it**, so you can move it, resize it and scroll back through chat. Press
  **Ctrl+Alt+C** again to lock it. The shortcut only works while the chat window is open: Stream Studio
  doesn't take those keys while it's closed. You can also click **Unlock chat window** on the chat in
  Studio or the **Chat overlay** page, or right-click the Stream Studio icon next to the clock. You can
  change or clear the shortcut on the **Shortcuts** page.
- **See-through and text size.** While it's unlocked, a small bar on top sets how dark the background is
  (it starts at 40 %) and how big the words are. The words are white with a dark edge, so they're easy
  to read over a bright, busy game.
- **Messages stay on screen.** New messages come in at the bottom, and older ones stay until newer ones
  push them off the top. They never fade away.
- **Only when you want it.** The chat window only opens when you open it, never by itself when a game
  starts or you go live. It remembers where you put it, its size, its look and whether it was locked. If
  it was open when you quit Stream Studio, it opens in the same place next time.
- **Games.** It shows over games in **Fullscreen (Windowed)** (World of Warcraft's name for borderless)
  and **Windowed**. A game in exclusive full screen can cover it. Stream Studio never touches your game:
  the chat window is just a window on top.
- **Viewers don't see it.** Game capture and window capture, which your scenes use to show your game,
  only show that game or window, never windows on top of it. Stream Studio also asks Windows to leave the
  chat window out of captures of your whole screen and out of screenshots. If Windows can't, and a scene
  shows the whole screen the chat window is on, the chat in Studio and the **Chat overlay** page tell you.
- **Closing Stream Studio closes it too.** Minimize Stream Studio instead of closing it while you play.
- Twitch is still the only chat Stream Studio reads, and it only reads: nothing is ever sent to your chat.

## What's new in 0.8.0

Your stream keys are safer on their way to the platforms. See
[How Stream Studio keeps your keys safe](#how-stream-studio-keeps-your-keys-safe).

- **Secure connections to Twitch and YouTube.** Stream Studio now sends your stream to Twitch and
  YouTube over a secure connection, so people on the same network (your home Wi-Fi, or a hotel's or
  café's) can't see your stream key on the way. If your Twitch or YouTube server was still the one
  Stream Studio filled in, it switches to the secure one by itself, once. A server you typed yourself is
  never changed.
- **Every secure connection is checked.** Before your key leaves your PC, Stream Studio makes sure it's
  really talking to the platform, the same way Windows checks a website. If it can't, it sends nothing,
  not even your key, and the platform's card on Go Live says what to try. It never switches to a
  connection that isn't secure by itself, and it keeps trying.
- **A warning for servers that aren't secure.** If the server for Twitch, YouTube or Kick doesn't use a
  secure connection, its card on Go Live says "This server isn't secure. People on the same network
  could see your stream key." For Twitch and YouTube, **Use the secure server** fixes it in one click. A
  server with a secure connection shows **🔒 Secure connection**. If you switch while you're live, your
  stream keeps its old connection until you click **Apply now** (or the next time you go live), and the
  card says so until then.
- **TikTok works as before.** TikTok doesn't offer a secure connection for streaming from apps, so
  Stream Studio sends to TikTok the same way other streaming apps do. The TikTok card on Go Live says
  so in one quiet line.
- **Allow OBS on another PC (My own OBS).** Only your other PC and this PC can send to Stream Studio
  now, and nobody else can push your picture off while it's arriving. Type your other PC's name or
  address (one that looks like 192.168.1.20) under the setting in Settings (when Stream Studio controls
  OBS on that PC, it lets that PC in by itself). Your picture still crosses your home network without a
  secure connection, and so do the web addresses in your browser sources (like Streamlabs widget links)
  when Stream Studio controls OBS on that PC. Settings now says so: use it only on a home network you
  trust.
- **OBS on another PC keeps your stream key there.** Stream Studio no longer reads OBS's stream settings
  from another PC, because they include your stream key. So **Set up OBS for me** doesn't back them up
  there: to go back, choose your service again in OBS on that PC (Settings → Stream).
- **Everything else carries over.** Your keys, platforms, scenes and settings stay as they were. TikTok,
  Kick and custom platforms keep the servers you had.

## What's new in 0.7.0

A sharper, smoother stream for Twitch. See [Stream quality](#stream-quality).

- **Sharp and smooth.** A new stream quality: 1080p, 60 frames a second, 6000 kbps. It's the best
  Twitch takes from Stream Studio, and it's made for games. It's the most work for your PC: easy for a
  graphics card, heavy for the processor.
- **Best fit.** When your graphics card makes the video, Sharp and smooth is marked **Best fit**. When
  your processor (x264) makes it, it's marked **Your PC may not keep up**, and Stream Studio says so
  plainly before you choose it and while it's in use.
- **Nothing changes by itself.** Your stream quality stays as it is until you pick another one, and the
  other qualities are the same as before.
- **TikTok follows Twitch.** With the built-in video engine, TikTok's own picture (**Vertical (crop)**
  at **Best**) gets as many frames a second as Twitch, up to 60. With **Sharp and smooth** that's
  1080×1920 at 60, which TikTok LIVE suggests for games. It's never sharper or smoother than Twitch,
  and never a higher bitrate: when Twitch gets less than 1080p (like **Smooth motion**), TikTok gets
  720×1280.
- **Other platforms.** YouTube, Kick and custom platforms get the same video as Twitch, unchanged.
  YouTube and Kick both take 1080p at 60 frames a second. For a custom platform, check what it takes.
- **Why not 1440p?** Twitch only takes more than 1080p at 60 frames a second through its Enhanced
  Broadcasting, which only works in apps Twitch supports (like OBS, Streamlabs and XSplit). Stream
  Studio sends Twitch one picture, as before.

## What's new in 0.6.0

Read your chat while you're live, without leaving Studio. See [Chat](#chat).

- **Chat in Studio.** Your Twitch chat shows beside the picture in Studio, newest at the bottom. Scroll
  up to read back: it stays where you are, and a button like **3 new messages** takes you back down.
  Click **Chat** to fold it away.
- **A logo on every message.** Each message shows the logo of the platform it came from, in Studio and
  in the chat box on stream. For now that's always Twitch: Twitch is the only chat Stream Studio reads.
- **TikTok comments.** TikTok doesn't let apps read LIVE comments yet, so they can't show in Stream
  Studio. You can read them in the TikTok app. The chat in Studio says so once, and it never shows on
  stream.
- **Twitch chat stays off TikTok.** TikTok's rules for going live don't allow chat from other sites.
  With the built-in video engine, Stream Studio keeps its chat box on stream and your Streamlabs chat
  boxes off TikTok's picture in every scene, including scenes without their own TikTok layout and
  scenes shown inside other scenes. Twitch shows chat as before. Where Stream Studio can't keep chat off
  TikTok (for example with your own OBS), Go Live tells you before you go live. See
  [Chat on TikTok](#chat-on-tiktok).
- **Your choice.** On the **Chat overlay** page, **Also show on TikTok** shows the chat box on TikTok
  anyway, and you can hide the Twitch logo on stream.
- Your chat settings (channel, filters, bots, blocked users and look) stay as they were.
- **Fix:** leaving a page straight after opening it (for example **Go Live** with TikTok on, or
  **Chat overlay**) no longer shows "Something went wrong on this page."

## What's new in 0.5.0

Moving and resizing things on the picture is calmer, and it does a lot more. See
[Move and resize](#move-and-resize).

- **One tidy panel.** Select something on the picture, and everything you can do to it is in one panel
  beside it. Right-click the picture for the same things.
- **Several at once.** **Ctrl+click** selects more than one thing, and **Ctrl+A** selects everything.
  Then line them up, spread them out evenly, center them as a group or move them together.
- **Turn, flip and fit.** Turn things 90° either way and flip them. Choose how a picture fills its box:
  **Fit**, **Fill** or **Stretch**.
- **Front to back.** **Bring to front**, **Bring forward**, **Send backward** and **Send to back**.
- **Snapping you control.** **Snap into place** can be turned off. Hold **Alt** and drag an edge to
  crop, as in OBS and Streamlabs.
- **Undo and Redo** for every move, resize, crop and layout, with no time limit: **Ctrl+Z**, and
  **Ctrl+Y** or **Ctrl+Shift+Z**.
- **One Undo and Redo for everything.** Two buttons at the top of every page (and **Ctrl+Z** / **Ctrl+Y**) take back or put back your last change, newest first, whichever page it was on. Edits to the soundboard, stickers, goals, timers, text, screens, alerts and the chat overlay are in it (a slider drag or typing is one step). Each button says what it would change; if a step can't be taken back, it says why. A quiet note appears after a change, with **Undo**; it closes by itself. Typing in a box keeps its own Ctrl+Z.

  **Recent changes** (the clock button beside Undo and Redo) lists your last changes, newest first, each with where you made it and how long ago. Pick one to undo it and everything after it; it stops, and says why, at a change that can't be taken back. Press **Ctrl+Z** and Stream Studio undoes only the change the button names, never a different one. **Try again** after a failure retries that same change.

  **The ⋯ menu on a card** (boards, sounds, sound groups, stickers, sticker groups, goals, timers, texts, screens and social links) offers **Rename** (**F2**), **Duplicate** (**Ctrl+D**), **Delete** (**Del**), **Move up** and **Move down** (**Alt+↑** / **Alt+↓**), wherever each makes sense. The keys work when the card itself (or its ⋯ button) is selected, never while you're typing or using a control inside it, and each command is one step in Undo. Copies of goals, timers, texts and stickers start hidden, so nothing appears on stream by surprise. Playing sounds, showing or hiding on stream, and starting or pausing timers are live controls, so they aren't in the list.
- **Undo and Redo beyond the picture.** Scenes (adding, renaming, deleting and restoring them), sources and their settings, effects (adding, turning on or off, moving, removing and green screen), the audio mixer (volume, headphones and the main mic), makeup looks (every slider, ready-made looks, **My looks**), and **My recordings** (rename, delete and bring in) are all in the same list. A deleted recording moves into a `trash` folder inside the recordings folder, so Undo gets the very same sound back; it is removed for good once Undo could no longer bring it back, or the next time Stream Studio starts. The **Magic Mirror** window has its own Undo and Redo buttons, change note and **Ctrl+Z** / **Ctrl+Y**, which use the same list. Muting and unmuting are live controls, so they aren't in it.
- **Undo and Redo for settings, shortcuts, destinations and more.** Every choice on the Settings page, each shortcut you set, change or clear, and each destination's on/off, mode, name and server are in the list. A stream key you change can be put back by Undo without ever being shown. Changes that would restart the video engine or the link are refused while you're live, with a plain reason. Deleted rewards can be re-created with Undo, and a deleted clip (**Delete this clip**) moves into a `.trash` folder so Undo brings it back. After changing your stream title, **Put back the previous title** restores it. Going live, ending the stream, a new overlay key and disconnecting ask first.
- **My layouts.** Save where things are, and put them back in one click, in any scene.
- **Your own TikTok picture.** With the built-in video engine, pick **TikTok** above the picture to
  arrange what TikTok viewers see in each scene, or hide things there. Twitch doesn't change. See
  [Arrange TikTok's picture](#arrange-tiktoks-picture).
- **Your Streamlabs phone layout.** **Copy from Streamlabs** now brings your vertical (phone) layout
  across as each scene's TikTok picture. Already copied your scenes with 0.4.0? Run it again: it
  offers each scene's TikTok layout on its own, without copying anything twice. See
  [Copy from Streamlabs](#copy-from-streamlabs).
- **Fixes to Copy from Streamlabs.** Things inside folders are no longer copied twice, and they keep
  their order. Scenes shown inside other scenes keep the right size and crop. Crops with fractions in
  them are kept.

## What's new in 0.4.0

You don't need to open OBS or Streamlabs any more. Everything you used them for is in Stream Studio
now:

- **Games.** **Add a source** → **Game** shows a game that's running, or **Any full-screen game**. If
  a game blocks capture (common with anti-cheat), Stream Studio offers to show the game's window or
  your whole screen instead. See [Games](#games).
- **Capture cards with their sound.** A capture card or camera can use its own sound, which shows up
  in the mixer with mute, volume and **Hear it in my headphones**. You can also choose its picture
  size, frame rate and video format. Buffering is off for capture cards, so the picture and sound stay
  in sync. See [Cameras and capture cards](#cameras-and-capture-cards).
- **Effects.** Every source has **Effects…**: a green screen, crop, colour correction, scale and sharpen
  for the picture, and noise removal, a noise gate and more for sound. See [Effects](#effects).
- **Copy from Streamlabs.** Copies your Streamlabs scenes with your widgets (alert box, chat box,
  goals and the rest), pictures, game capture, camera, sound and effects, resized to fit your picture.
  See [Copy from Streamlabs](#copy-from-streamlabs).
- **Bring my changes over from OBS.** Changed something in OBS, like adding a new scene? Stream Studio
  shows only what's new or different, and you pick what comes over. It makes a backup first, and
  **Undo** puts everything back. See [Bring my changes over from OBS](#bring-my-changes-over-from-obs).
- **Camera in use.** If another app has your camera or capture card, Stream Studio tells you (and
  names OBS or Streamlabs if one of them is open), with a **Try again** button. Go Live warns you when
  OBS or Streamlabs is open, because they can hold your camera and your graphics card's video encoder.
  See [When another app has your camera](#when-another-app-has-your-camera).
- **No OBS steps.** With the built-in engine, nothing asks you to open OBS: every source's settings
  are in Stream Studio. New installs start with the built-in engine. If you already chose your own
  OBS, that stays as it is.
- **Quicker updates.** Updates now keep the streaming tools and the video engine, so there's no
  320 MB download after each update. That's true for the update from 0.3 too.

## Install

**Requirements:** Windows 10 (version 2004 or later) or Windows 11, 64-bit. You don't need OBS or
Streamlabs: Stream Studio downloads OBS's video engine for you. (If you choose
[My own OBS](#my-own-obs-advanced) instead, you need OBS Studio 28 or newer.)

1. Build `StreamStudio-win-Setup.exe` with `build/package.ps1` (see [Packaging](#packaging)).
   To run from source without creating an installer, see [Build and test](CONTRIBUTING.md#build-and-test).
2. Run it. It installs just for you, so you don't need admin rights. It adds Start menu and desktop
   shortcuts and installs the Microsoft Edge WebView2 runtime if it's missing.
3. The installer isn't code-signed yet, so the first time Windows shows **"Windows protected your PC"**.
   Click **More info** → **Run anyway**.

`StreamStudio-win-Portable.zip` is the same app without an installer: unzip it anywhere and run
`StreamStudio.exe`.

For a published release, `build/install-latest.ps1` can do the download, SHA-256 check, GitHub
attestation check and per-user install in one process. See [Managed deployment](#managed-deployment)
for the checks, runner setup and enterprise rollout steps. Run it only when Stream Studio is not live:
the silent update closes the app and everything it started.

**Updating to a new version:** do it when you're not live, because the installer closes Stream Studio
and everything it started (and that would end your stream).

1. Run the new `StreamStudio-win-Setup.exe` (and **More info** → **Run anyway** if Windows asks).
2. It says **Stream Studio is already installed** and asks whether to update to the new version.
   Click **Update**.
3. Stream Studio opens again. Your settings, scenes, stream keys, media, OBS backups and platforms are
   kept (they live in `%APPDATA%\StreamStudio`).
4. The streaming tools and the video engine are kept too (they live in
   `%LOCALAPPDATA%\StreamStudioData`), so there's nothing to download again. When you update from
   0.3, Stream Studio moves them there by itself. The first time the video engine starts after that,
   it gets game capture's files (about 1 MB), which takes a moment ("Getting game capture ready…").

**Uninstall:** Windows Settings → Apps → Installed apps → Stream Studio → Uninstall. This removes the
app and its downloaded streaming tools, video engine and logs (in `%LOCALAPPDATA%\StreamStudioData`),
but it keeps your settings, scenes, stream keys and media in `%APPDATA%\StreamStudio`, so reinstalling
picks up where you left off. Delete that folder too to remove everything.

## First run

A short setup wizard walks you through everything, and you can skip any step:

1. **Video engine.** "How should Stream Studio make your picture?"
   - **Built-in (recommended):** Stream Studio makes your picture and sound itself. No extra video app
     needs to be installed or open. It's already picked for you.
   - **My own OBS (advanced):** Stream Studio controls OBS Studio on this PC in the background. Choose
     this if you rely on OBS plugins.

   If OBS or Streamlabs is on this PC, the built-in choice offers **Copy my scenes from OBS** and
   **Copy my scenes from Streamlabs**, so your camera, screen, widgets and sound are ready straight
   away (see [Copy your scenes from OBS](#copy-your-scenes-from-obs) and
   [Copy from Streamlabs](#copy-from-streamlabs)). You can change your choice later in Settings, under
   **Video engine**.
2. **Streaming tools.** Stream Studio downloads free tools from their official GitHub releases:
   [MediaMTX](https://github.com/bluenviron/mediamtx) 1.21.1 (MIT licence), which receives your
   stream, and [FFmpeg](https://www.gyan.dev/ffmpeg/builds/) 9.0.2 essentials (GPL-3.0), which sends it
   to each platform. That's about 140 MB. With the built-in engine it also downloads the video engine:
   the official portable zip of [OBS Studio](https://obsproject.com) 32.2.2 (about 180 MB,
   GPL-2.0-or-later), of which it keeps only the engine (about 330 MB unpacked). Each download is
   checked against a pinned SHA-256 hash before it's used. No internet on that PC? Download the same
   zips elsewhere and choose **I already have the zip**, or point it at an FFmpeg you already have.
3. **Pick platforms** and **Keys.** Choose Twitch, TikTok and any others, then paste each stream key.
   For TikTok you also need its server URL, and you need TikTok LIVE access (see below).
4. **TikTok orientation.** **Vertical (crop)** is recommended for phones. You can also pick
   **Vertical (fit)** or **Landscape (as-is)**.
5. **Connect OBS** (only with My own OBS). Let Stream Studio set up OBS for you (see
   [My own OBS](#my-own-obs-advanced)), or follow the copy-and-paste steps. **Open OBS automatically,
   minimized to the tray, when Stream Studio starts** is on by default: OBS keeps working in the
   background (its icon sits next to the clock), and you change your scenes, camera and sound in
   [Studio](#studio-change-what-viewers-see) instead.

Nothing streams anywhere until you go live.

## Closing Stream Studio

The first time you click the window's **X**, Stream Studio asks what X should do:

- **Quit Stream Studio** (the default) closes Stream Studio and everything it started: the video
  engine, the web pages your scenes show and the streaming tools. With your own OBS, it also closes the
  OBS that Stream Studio opened (see [OBS in the background](#obs-in-the-background)).
- **Keep it running in the tray** hides the window, and Stream Studio keeps working next to the clock,
  so your shortcuts, alerts and overlays keep working. To quit, right-click the Stream Studio icon next
  to the clock and choose **Quit**.

**Remember my choice** is ticked, so it only asks once. To change it later, go to Settings → **App** →
**When I close the window**.

If you're live when you click X, Stream Studio asks first: **End stream and quit**, **Keep streaming in
the tray** or **Cancel**. **Quit** on the tray icon asks **End stream and quit?** while you're live.

- The window goes away straight away, and closing usually takes 1 to 3 seconds. Stream Studio saves
  your scenes, stops the video engine the proper way and closes the streaming tools.
- If something gets stuck while closing, Stream Studio ends itself after 10 seconds (sooner when Windows
  is signing out), and everything it started ends with it, so nothing is left running in the background.
- Signing out of Windows or shutting down the PC closes everything the same way, as fast as Windows
  allows.
- If you open Stream Studio again while it's still closing, it waits for the old copy to finish and then
  opens. If that takes more than 15 seconds, it asks whether to keep waiting.
- If Stream Studio was ended some other way (for example in Task Manager), it closes anything it left
  running the next time it starts. It only ever closes its own helpers, never other apps like
  Streamlabs or an OBS you opened yourself.

## Going live on Twitch and TikTok

The **Go Live** page is your control room. It shows what viewers see (marked **LIVE** or **Not live**),
your scenes (one click switches what viewers see), what viewers hear (your mic and other sounds, each
with a level meter and a **Mute** button), a card for each platform, and the **Go live** /
**Stop streaming** button.

1. Open Stream Studio. The video engine starts by itself in the background, and every camera starts
   off. The small pill at the top of the sidebar says **Video engine: Ready** when it's done. (With
   your own OBS, OBS opens by itself in the background instead. If it doesn't, click **Start OBS**.)
2. On the **Go Live** page, turn on the platforms you want. The **Pre-flight checklist** shows anything
   that's missing.
3. For TikTok, paste today's key into **Paste today's TikTok key** (see below).
4. When you're ready to be seen, turn on **Camera** beside **Go live**. It affects the scene viewers
   currently see; switching scenes gives the new scene its own camera state.
5. Click **Go live**. That's all: the video engine starts sending your picture, and Stream Studio
   passes it on to every platform. (With your own OBS, OBS starts streaming by itself if Stream Studio
   is connected to it. Otherwise, click **Start Streaming** in OBS.)
6. Each platform card shows **Connecting**, **Live** (with uptime) or **Retrying** (with the reason).
   If one platform fails, the others keep going, and Stream Studio keeps retrying it.
7. Click **Stop streaming** when you're done (with your own OBS, **Stop Streaming** in OBS works too).

The pill at the top of the sidebar only says **● Live on 2 of 2** (with how long you've been live) when
your platforms really are getting your stream. If your picture is being sent but a platform isn't
working (for example, Twitch rejected the key), it says **Not reaching Twitch** or **Not reaching 2
platforms** instead, and **Connecting…** while it's still trying. Click it to open Go Live and see why.

If Streamlabs (or, with the built-in engine, OBS Studio) is open, Go Live says so: it can hold your
camera and your graphics card's video encoder, which can make your stream stutter. Close it before you
go live if you can. Stream Studio never closes other apps for you.

With the built-in engine, the **Makeup and touch-up** card under the picture switches makeup on or
off for the cameras in it: see [Makeup and touch-up](#makeup-and-touch-up).

You can also go live and stop with a key or a Stream Deck button: see
[Shortcuts and Stream Deck](#shortcuts-and-stream-deck).

### Record commentary videos without going live

Open **Record** in the sidebar to record the built-in engine's current scene and sound to
**Videos → Stream Studio** without sending it to any platform. It shows what's being recorded, your
sound, your scenes and a recording clock.

- **Start recording** / **Stop recording**, on **Record**. Stop recording before going live; Go Live
  waits until you do. The pop-out soundboard also has **Record video** to start or stop local
  video recording; its separate **Record sound** button records a soundbite instead.
- **Pause** and **Resume**: nothing is recorded while paused, so the video has no dead time to cut
  later (for example, while a game loads).
- **Mark this moment** remembers a time in the video, such as a funny moment or a new topic. Marks
  are saved beside the video as `<video>.mp4.streamstudio.json`, so they survive a crash.
- **Your voice on its own track.** Every microphone in your sound list is also recorded on a second,
  voice-only sound track. The first track is the full mix, so the video plays normally anywhere; other
  editors can use the second track too.
- Recordings use constant quality (the graphics card's encoder when available) with a picture change
  point every 2 seconds, which suits editing better than a stream's fixed bitrate.
- **Makeup and touch-up:** the card under the picture switches makeup on or off for each camera in
  it, and **Adjust…** opens every setting: see [Makeup and touch-up](#makeup-and-touch-up).
- **Shortcuts and Stream Deck:** set **Start/stop recording**, **Pause/resume recording** and
  **Mark this moment** on the Shortcuts page to control recording from a game.

When you stop, **Edit this video** appears (it's also under **Edit in ReelForge** on
**Editing**):

- **Cut out my pauses** finds the moments you aren't talking, using the voice-only track, and removes
  pauses longer than half a second, 1 second (the default) or 2 seconds. A little time is kept before
  and after your words so sentences aren't clipped. Videos without a voice track (such as recorded
  streams) can use it too, but loud game moments then count as talking, so it's off by default.
- **Start a new piece at each marked moment** splits the video at your marks.
- ReelForge opens with the result as separate pieces on the timeline, so you can trim, delete or
  restore any cut, then add captions, text and music. Your original video is never changed.

This requires the built-in video engine; it does not control recording in a separate OBS
installation. Videos you record here are kept even when automatic cleanup is on. The five-minute and
voice-activated clip controls apply to recorded streams, not these videos.

### News: produce a news broadcast

Open the collapsible **News** section in the sidebar. **Broadcast** is the control room, **Scripts**
is the private script library, **Editions** builds and refines the show, and **About** maps the
standard broadcast pieces to the tools in Stream Studio. News uses the same scenes and overlay as the
rest of Stream Studio rather than making a second copy of them.

#### Scripts: write a reusable script

Open **News → Scripts** and press **New script**. The plain-text editor fills the middle of the page,
and saved scripts appear in the file column on the right, with the most recently touched one first.
Name the script at the top, then write without formatting. Add more sections when different rundown
types need different parts of the same script. Each section has a **Rundown type** chooser.

When no script remains, the editor shows **Create a script**. After you make the first one, or bring
the last deleted script back with **Undo**, that script is selected and ready in the editor. Deleting
a script also removes its links from every edition. The file stays private to `shallot.json`; script
words never enter the browser-source `studio.json` model.

#### Editions: build and refine the show

Open **News → Editions**, then choose an edition or press **New edition**. Name it in the toolbar.
Create a custom rundown type here when the built-in open, top story, report, interview, weather,
sports, break and close labels do not fit. The built-in types and any custom types are available in
both story editors and script sections.

Use the paper rundown to add, pick, move and delete stories. Build the selected story with a slug,
headline, rundown type, scene, planned length, presenter, role and location. Under **Script**, link
the story to a saved script. Broadcast reads the script sections whose rundown type matches that
story; if no section matches yet, it reads all of the linked script.

After a segment has been recorded from **Broadcast**, its saved take is linked in the **Refine**
rail. Open it in **ReelForge**, mark it refined and continue to the next segment. Rundown links,
recorded takes and refinement state stay with their named edition.

Your network starts out as **The Glomerulus**, named after the kidney's tiny blood filters: the news
source that filters everything so only the TRUTH gets through. Its slogan, **Your filter to the
TRUTH**, follows the label at the start of the ticker; change the network name, the slogan, the
ticker label and the headlines in the **Graphics desk**. A rundown saved before this that still had
the old sample name (SHALLOT or NEWS) becomes The Glomerulus once, with its ticker if you never changed the
sample one. If you had named your network yourself, it keeps its name and the classic look, with no
slogan, until you pick a theme. Pick a **Theme** at the top of the page:

- **The Glomerulus** (the default): kidney maroon and filtered gold. The rundown is printed on the
  network's letterhead, and the bug, lower third and ticker shout in Impact.
- **Classic newsroom**: the original graphite and signal-red look.

The theme changes the page straight away. Viewers see it on the bug, lower third and ticker the next
time you take each one, and **Preview** shows it before then. Changing the theme is one step in
**Undo**, like any other edit.

Choose **Record segments** for a report that will be edited into one episode:

1. In **Editions**, pick a story, assign its scene and length, and link a script. In **Broadcast**,
   select that edition and story.
2. Press **Record this segment**. Recording starts first, then the selected scene, transition, lower
   third, network bug and ticker are taken into the saved picture.
3. Stop the recording, open **Editions**, and open the linked take in **ReelForge**. The shared editor can cut pauses,
   trim the package, add captions, text and music without changing the original MP4.
4. Mark the take **refined**, then press **Record next segment**. News cues the next rundown item in
   Broadcast while preserving the one you just finished.

Choose **Live newsdesk** to use the same rundown on a live broadcast. Start the platforms from
**Go Live**, then use **Take to air** to apply the selected scene and the engine's real transition.
Editing a name, headline, script or the theme does not change the viewers' picture until you take it.
The bug, lower third and ticker can also be taken or removed one at a time.
Press **Take News off air** to remove all News graphics and clear the on-air story. The current scene
stays on and your stream keeps running.

The teleprompter is centered above the scene. It reads the linked script from the selected edition
and does not add the words to the broadcast picture. While **Broadcast** or **Scripts** is open,
Windows is asked to leave the entire Stream Studio window out of supported screen captures; if it
cannot, script text is hidden. Script text, mirroring, size and speed are saved in `shallot.json`,
not the browser-source `studio.json` payload. Turn on **Scroll script** when the presenter is ready;
**Open Scripts**, **Back to top**, **Mirror text** and **High contrast** are presenter controls, not
on-stream graphics.

The **Broadcast kit** under **News → About** names the standard pieces of a complete news package:
rundown, program monitor, anchor shot, package/B-roll, lower third, network bug, headline slug,
ticker, full screen, transition, teleprompter and audio mix. Each one points to the place where it
is built in Stream Studio, including the new Scripts and Editions workspaces. The managed News text
(**News network bug**, **News lower third** and **News ticker**) starts in the normal **Text &
banners** model, so its position and look can still be refined on that page. A colour or font you set
there stays until you pick another theme; its size and position always stay.

### Record streams, save highlights and edit in ReelForge

**Record every stream to this PC**, beside **Go live**, is on by default. Turn it off before going live
if you do not want a recording; your choice is remembered. The built-in engine and your own OBS both
use the same recording feature. It saves the normal landscape stream, including the sound viewers
hear, as an MP4 in **Videos → Stream Studio**. It stops recording when the stream stops. Recording
copies the incoming picture without another video encoder or any upload.

**Automatically remove old full stream recordings** is off by default, so an update never removes
recordings you already have. If you turn it on, the starting defaults are **30 days** and **100 GB**.
Before a new recording starts, Stream Studio removes only completed full-stream MP4s that it created
and marked after this feature was installed, directly in **Videos → Stream Studio**: first ones older
than the age limit, then the oldest until the full-stream total is at or below the storage limit.
Reaching either limit is enough. The recording in progress, clips, ReelForge projects and exports,
imported videos, files with other names, subfolders and linked folders or files are never cleanup
targets. A cleanup error is shown and the stream still starts.

When the recordings drive has less than **10 GB** free, the Go Live page warns before recording starts
and keeps checking while recording. The warning never interrupts the stream; make room in Windows if
you want to protect the rest of the recording.

In **Setup → Settings → Clips**, set how many seconds to keep **Before Clip** and **After Clip**. The
starting choice keeps 60 seconds on each side, for a 2-minute clip. The two sides must total between 1
and 300 seconds. Pressing **Clip** in the chat window or the Go Live page starts that window at that
moment. Stream Studio waits for the selected time after the press while recording keeps running, then
saves the complete window as an MP4 in **Videos → Stream Studio → Clips**. If the stream is shorter or
ends first, it keeps the footage that is available. Only one clip is made at a time.

Turn on **Save a clip when I say my phrase** and choose the **Words to listen for** in the same Clips
section. The phrase is matched in English on this PC, through the default Windows microphone, and only
while a stream recording is running. The phrase, like the other clip choices, is remembered. Speech
recognition must be installed in Windows; if it cannot listen, the page explains what to check. The
Clip button works without a microphone.

The clip is prepared from the latest complete pieces of video. Saving can take a little while and can
finish after you stop streaming; its decoder, filter and encoder pools are each limited to two threads.
Your full recording is never trimmed or replaced.

Open **Editing** in the sidebar, then **Edit in ReelForge**. The real
[ReelForge editor](https://github.com/ghuumi/reelforge) is included in Stream Studio and opens in its
own in-app window, with the selected recording already on its timeline. Trim, split, add captions, text
and music, change the canvas shape, and export there. Editing is offered after streaming so it does not
compete with the live picture. **Open ReelForge** opens its project library; **Open a recording or clip**
inside its window can choose another local MP4.

**Add Stream Studio sounds** brings the readable sounds on your current Stream Studio soundboards into the
open ReelForge project as sound effects, one after another from the playhead. Repeated uses of the same
sound are added once, and the soundboard itself is not changed. **Add Soundboard backup** opens a backup
made by the separate Soundboard app, whether it came from the desktop, web or mobile version; share or copy
a phone backup to this PC first. These backups stay portable and Stream Studio removes only its temporary
working copies after the sounds are added.

ReelForge runs locally, without a website sign-in, and keeps its projects in
`%APPDATA%\StreamStudio\reelforge`. Its project library is separate from ReelForge in your web browser
or phone. Original recordings remain in Videos and are kept on uninstall. Optional auto-captions
download one of two speech models from Hugging Face the first time they are used, then keep it on your PC.
The speech engine itself comes with the editor, and Stream Studio only lets captions fetch the one version
of each model it was tested with. Pasting a link to a video contacts that link's site, as a browser would.
Use ReelForge's backup feature to keep an extra copy of editing projects. Closing the editor normally
waits for pending changes to save.
A failed save or unfinished import keeps the editor open and cancels normal Stream Studio quits;
Windows shutdown can still force it closed. If ReelForge doesn't answer at all within 5 seconds when you
quit Stream Studio, it's closed without saving, so a stuck editor can't stop Stream Studio from closing.

Nothing uploads clips automatically in this version. YouTube and other account connections are a
separate follow-up; TikTok's official posting rules require approval for each post, rather than
unattended posting for a private-use tool. Export the clip locally and upload it yourself for now.
Recordings can be large (about 2.8 GB per hour at 6000 kbps plus sound). Nothing deletes old recordings
for you. A full disk or a recording problem is shown beside Go Live and does not stop the livestream.

### Keep a private copy in your own cloud library

**Cloud library** is an optional off-PC copy of finished videos, clips, sounds and artwork. Stream Studio
never sends or moves anything by itself. After setup, you choose **Send my files** or **Bring files back**,
and **Cloud files** shows you what the library holds. The library belongs to your own Azure subscription,
stays private, and accepts only your Microsoft account.

The Azure setup is a one-time operator task. It creates billable Azure resources, so check the subscription
and estimated cost before continuing. The command needs PowerShell 7, the .NET 10 SDK, Azure CLI and Azure
Functions Core Tools. With those installed:

1. Open the Stream Studio source folder in PowerShell and run `az login`.
2. Pick a library name of 3–18 lowercase letters or numbers and an Azure location, then run:
   `pwsh .\build\azure-cloud-library.ps1 -Name yourname -Location westus3`.
3. The script creates the storage and sign-in, deploys the cloud library, and copies one setup code to the
   clipboard. If clipboard copy is unavailable, copy the whole line after **Setup code:**.
4. Open **Cloud library** in Stream Studio, press **Paste code**, then **Connect library** and
   **Sign in with Microsoft**. The first sign-in may ask you to approve the app once.

The script also prints the library address. *Experimental:* with an up-to-date library, pasting just that
address (for example `https://yourname-broker.azurewebsites.net`) instead of the setup code works too;
Stream Studio asks the library for its two IDs, which it shares without sign-in. Older libraries
answer that they need their latest update; use the whole setup code for those, or update them as described
below.

The setup code contains IDs and addresses, not a password. Removing the library in Stream Studio forgets the
connection on this PC; it does not delete the Azure resources or the files in them. Delete the resource group
and the app registration in Azure when you no longer want to pay for or keep the cloud library.
Your Microsoft sign-in is encrypted in `secrets.dat` for your Windows account and survives app restarts, so
Stream Studio can renew it quietly when you open a library page. Use **Sign out** to forget only the sign-in, or
**Remove library** to forget both the sign-in and the connection details from this PC.

#### See what's in your library

Open **Cloud files** in the sidebar to see everything the library holds, like a folder window. Pick a folder
from the list: **All files**, **Videos** (your recordings, clips, exports and reels together), **Recordings**, **Clips**,
**Exports**, **Reels**, **Sounds**, **Artwork** or **Other files**. Search by name or type, and sort by **Newest first**, **Oldest first**,
**Name (A to Z)** or **Largest first**. Each file shows its type, size, when it was added and whether it's
**Sending…**, **On this PC too** or **Only in your library**. A line above the files shows how much of the library
is used. Sounds and pictures you add on Stream Studio's pages are saved on your PC under a long string of letters
and numbers, so that's the name the library shows for them.

The list also includes every file under `reelforge/uploads/` in the same private container, including
dated subfolders and formats Stream Studio does not send. For the `sscreatorlibdata` account this is
`https://sscreatorlibdata.blob.core.windows.net/creator-library/reelforge/uploads/`. These entries show
**ReelForge (view only)**: open ReelForge to work with them. **Bring files back** and **Clear videos**
leave them alone. Their sizes count toward the displayed usage and the space available for new uploads.
ReelForge's generated date and random prefix are hidden from the displayed file name.

**Reels** holds videos uploaded by ReelForge, both new uploads through the shared library and existing videos
under `reelforge/uploads/`. Existing files stay exactly where they are; no migration is needed. Connect ReelForge
with the same Stream Studio setup code and Microsoft account to browse the same library. Reels are view-only
in Stream Studio: **Bring files back**, **Resync videos** and **Clear videos** leave them alone. Open ReelForge
to download or manage them. Existing uploads can be downloaded there, but not removed through the shared broker.

An existing library needs the updated broker deployed before these files appear. Run
`pwsh .\build\azure-cloud-library.ps1 -Name yourname -Update` with the same name you used for setup. It
publishes the updated cloud library to the existing function app, adds any missing sign-in redirects
(below) to the existing app registration, and prints the setup code again. It creates nothing new and keeps
your files. Publishing by hand from `src/StreamStudio.CloudLibrary` with
`func azure functionapp publish <your-existing-function-app>` still works but doesn't add the redirects.
Keep the existing `LIBRARY_STORAGE_ACCOUNT` and `LIBRARY_CONTAINER` settings pointed at the shared
account and container; no public access, storage keys or new sign-in permissions are needed.
The updated broker keeps older clients working by showing reels as view-only exports unless a client sends
`X-StreamStudio-Library-Capabilities: reels`. Updated Stream Studio and ReelForge send this header and see the
`reel` role instead. Catalog entries keep their actual role; the compatibility view does not rewrite files.
For ReelForge on Android, the same Microsoft app registration also needs the mobile redirect
`io.github.monicariverawork.reelforge://oauth2redirect` (and
`io.github.monicariverawork.reelforge.experimental://oauth2redirect` for the experimental build),
alongside Stream Studio's `http://localhost` redirect. The setup script registers all three for new
libraries, and `-Update` adds any that are missing. Shared-library sign-in in ReelForge currently uses
the native Android app, not the browser; it needs no browser CORS changes.

*Experimental:* once connected, the **Use this library in ReelForge** card on the **Cloud library** page
gives the setup code to your phone. **Copy setup code** puts it on the clipboard, and **Show code to scan**
shows it as a square code your phone's camera can read; copy the text it shows. Paste it into ReelForge's
cloud storage settings and sign in with the same Microsoft account. If ReelForge can't open the Microsoft
sign-in, run the setup script with `-Update` so the library allows ReelForge.

The list keeps itself up to date while the page is open: about every 15 seconds, every few seconds while
something is being sent or stored, and every 30 seconds while a stream or a recording is running. **Refresh**
looks straight away. The page only looks quietly in the background, so it never opens a sign-in window by itself:
if you're signed out, it says so and offers **Sign in with Microsoft**. If the library can't be reached, the page
keeps the last list, says when it was from, and tries again after 15 seconds, then 30, then every minute.

#### Which formats are sent

Stream Studio sends only a few kinds of file, so those copies open on any device: videos as **MP4**, sounds
as **MP3**, and pictures as **PNG**, **JPG** (or **JPEG**) or **GIF**. **Send my files** sends every file in one
of those formats. Stream Studio goes by what's inside a file, not by its name, so a file with the wrong ending
is still treated as what it really is.

| On your PC | In your library |
|---|---|
| A finished recording or clip (`.mp4`) | Sent exactly as it is. A long video is never re-encoded. |
| An MP3 sound | Sent as it is. |
| A WAV or Ogg sound | Converted to MP3 first. |
| A PNG, JPG, JPEG or GIF picture | Sent as it is. A JPEG keeps its own `.jpg` or `.jpeg` ending. |
| A still WebP picture | Converted to PNG first. |
| An animated WebP picture | Converted to GIF first. |
| A WebM sticker | Not sent. The library doesn't keep WebM stickers, so it stays on this PC. |

The library's copy gets the new ending (`Fight night.wav` becomes `Fight night.mp3`). Your original file is
never changed or deleted: the converting is done on a temporary copy that's removed once it has been sent.
Converting uses the streaming tools, so until they're installed (**Install streaming tools** on **Go Live**)
those files stay on your PC and the run says how many are waiting. A file the library can't keep at all (it's
empty, too large, or a kind of file it doesn't take, such as a WebM sticker) stays on your PC too. **Cloud
library** lists it under **Kept on this PC only**, with the reason, and looks at it again only after the file
changes or you press **Try again**.

#### Sending waits while you stream or record

**Send my files**, **Bring files back**, **Resync videos** and **Remove and resync** don't start while a stream
or a recording is running. Their buttons are switched off, with a note that says why. If you go live or start
recording while one of them is running, it stops there: what was already sent or brought back is kept, and
nothing starts again by itself. When you're finished, press the button again and it carries on with what's left.

That way Stream Studio never reads a recording that's still being written, and never competes with your stream
for the disk or the connection. As a second safeguard, a file that another program still has open is skipped
and tried again next time. **Bring files back** only takes files the library has finished storing, never one
that's still being sent to it. **Clear videos…** and the **Cloud files** list keep working while you're live,
because they don't touch anything on your PC.

#### Clear your videos and send them again

On **Cloud files**, **Resync videos** sends the recordings and clips on this PC that the library is missing. It
checks the library's real list first, so a video that was removed from the library is sent again, and one the
library turned down earlier gets another look.

**Clear videos…** removes your videos (recordings, clips and exports) from the library. It asks first, and says
how many videos and how much space will go. Your recordings and clips on this PC aren't touched, and you can send
them again at any time. Choose **Remove** to clear them, or **Remove and resync** to clear them and send the
recordings and clips on this PC again straight away, so the library ends up matching those folders.

A video that is **only in your library** (it's no longer on this PC) would be gone for good, so it stays unless
you tick **Also remove … only in your library**. **Remove** checks again right before each video goes, so a
recording that was deleted or moved after the list was shown is left in your library too, and the result says
how many were left. Sounds and artwork are never removed by **Clear videos…**.
Nothing on these pages ever deletes a file on your PC.

#### Move your settings to another PC

*Experimental.* The **Your settings on another PC** card on the **Cloud library** page copies your Stream
Studio setup from one PC to another through your cloud library. Connect the same library on both PCs and sign
in with the same Microsoft account.

1. On the PC that has your settings, type a password of at least 8 characters twice and press **Save my
   settings to the library**. You'll need this password on the other PC. Stream Studio can't get it back if
   it's forgotten.
2. On the other PC, press **Look for saved settings**, pick a copy (each is named after the PC it came from and
   when), type its password and press **Bring these settings here**. Confirm that you want to replace this
   PC's settings.
3. Press **Restart now** (or close and open Stream Studio yourself). The settings are swapped in as Stream
   Studio opens, before anything uses them. **Keep this PC's settings** throws the waiting copy away instead.

A copy holds `settings.json`, `studio.json`, `shallot.json`, `layouts.json`, `face-looks.json`, the video
engine's `scenes.json` and `engine-settings.json`, and the `media\`, `recordings\` (My recordings, without
deleted ones waiting in `trash`) and `obs-pictures\` folders. It also holds your stream keys and your
Twitch, Kick and YouTube sign-ins, with private scene links (like a Streamlabs widget's) unlocked so the other
PC can lock them again for itself. The whole copy is locked with your password (PBKDF2-SHA256 and AES-256-GCM)
on this PC before it's sent, so the library, Azure and anyone who reaches the file see only scrambled bytes.
Paths that point into Stream Studio's own folders are changed to the other PC's folders.

Each PC keeps its own window places, microphone and speakers, OBS and FFmpeg programs, local network relay
choices and whether it opens with Windows. It also keeps its own cloud library sign-in, its own private
publish key and its OBS stream settings backup. Not included: your stream recordings and clips (send them with
**Send my files**), the video editor's projects, the scene backups in `engine\backups`, `obs-backups\`, and
the cloud library's own records. Twitch may accept a sign-in on only one PC at a time; if Twitch asks you to
connect again on one of them, connect it there.

Before swapping, this PC's current files (and its `secrets.dat`) are moved to a dated folder in
`%APPDATA%\StreamStudio\settings-backups`, so nothing is lost. The newest 3 of these safety copies are kept.
If anything goes wrong part way, everything is put back and the card says the settings couldn't be brought
over. Saving and bringing over wait while you stream or record.

Settings copies need the updated library: run `pwsh .\build\azure-cloud-library.ps1 -Name yourname -Update`
once. Until then the card says the library needs its latest update. Older Stream Studio versions and
ReelForge never see settings copies: the library only lists them to a client that sends
`X-StreamStudio-Library-Capabilities: settings` and they don't appear in **Cloud files**. Once a copy has been
saved, don't publish an older broker over the update, because an older broker can't read a library that holds
settings copies.

Stream keys are like passwords. Stream Studio hides them on screen, encrypts them on disk and masks them
in every log and error message. It sends them to Twitch, YouTube and Kick only over a secure connection
it has checked: see [How Stream Studio keeps your keys safe](#how-stream-studio-keeps-your-keys-safe).

### Twitch

- **Stream key:** Twitch [Creator Dashboard](https://dashboard.twitch.tv/) → Settings → Stream →
  Primary Stream key → Copy.
- **Server:** `rtmps://ingest.global-contribute.live-video.net/app` (the default, with a secure
  connection). Twitch sends you to its nearest server automatically. Versions before 0.8.0 used
  `rtmp://live.twitch.tv/app`, which isn't secure; 0.8.0 switches it once by itself. If you typed
  another server and it isn't secure, Twitch's card says so, and **Use the secure server** switches back
  to the default.
- **Streaming to several platforms:** Twitch allows simulcasting for everyone, as long as your Twitch
  stream is the same or better quality than on the other platforms, and you don't send Twitch viewers
  to watch somewhere else. Stream Studio sends your stream to Twitch unchanged, so Twitch always gets
  the best version.
- **Best quality:** from apps like Stream Studio, Twitch takes up to 1080p at 60 frames a second and
  6000 kbps ([Twitch's broadcasting guidelines](https://help.twitch.tv/s/article/broadcasting-guidelines)).
  Pick **Sharp and smooth** in [Stream quality](#stream-quality) for that. More (like 1440p) needs
  Twitch's Enhanced Broadcasting, which only works in apps Twitch supports.

### TikTok

- **Who can stream from a PC:** TikTok decides who gets LIVE access. You usually need to be 18 or older
  and have about 1,000 followers, and it depends on your region.
- **Server URL and stream key:** open [TikTok LIVE Producer](https://livecenter.tiktok.com/producer)
  (or the "Stream to PC" option in the TikTok app), set up a LIVE and copy the **Server URL** and
  **Stream Key**.
- **The key changes every time you go live.** Paste the new one into **Paste today's TikTok key** on
  the Go Live page. You can paste the key alone or the whole `rtmp://…?expire=…&sign=…` address. It's
  used the next time you go live. If you're already live, click **Apply now** on the TikTok card to
  reconnect TikTok with the new key; the other platforms aren't interrupted.
- **Vertical video:** TikTok is portrait, so the TikTok card is set to **Vertical (crop)** by default.
  Stream Studio keeps the middle part of your 16:9 picture and sends it as 1080×1920, with as many
  frames a second as Twitch gets, up to 60 (TikTok's own LIVE app goes up to 60, and suggests 1080p at
  60 for games). Keep your camera and anything important inside the **vertical safe zone**; the
  preview and the sticker editor show it. With the built-in video engine, you can arrange each scene's
  TikTok picture yourself instead (see [Arrange TikTok's picture](#arrange-tiktoks-picture)); it takes
  the place of the middle part, so your PC still makes the same two videos. **Vertical (fit)** sends the
  whole picture instead, over a blurred copy of itself. Both need extra encoding work: Stream Studio
  uses your graphics card's encoder (NVIDIA, Intel or AMD) when it can, and warns you if your PC can't
  keep up. Choosing **Light** quality in Settings (720×1280, 30 fps) helps on slower PCs.
- **Never better than Twitch:** TikTok's picture is never sharper or smoother than Twitch's, and never
  a higher bitrate (up to 6000 kbps at **Best**, 3000 at **Light**). When Twitch gets less than 1080p,
  TikTok gets 720×1280.
- **No secure connection:** TikTok doesn't offer one for streaming from apps (its Server URL starts with
  `rtmp://`), so Stream Studio sends to TikTok the same way other streaming apps do, as before. The
  TikTok card on Go Live says so. TikTok gives you a new key every time you go live.
- **Going live with TikTok LIVE Studio instead:** if you go live on TikTok with TikTok's own app for PCs,
  Stream Studio can share your camera with it. See
  [Camera window](#camera-window-share-your-camera-with-tiktok-live-studio).

### YouTube, Kick and custom platforms

- **YouTube account:** On the **YouTube** page, enter the client ID and client secret from a Google Cloud
  **Desktop app** client with YouTube Data API v3 enabled, then approve the connection in your browser.
  Google asks for permission to manage your YouTube account, including videos. Your app details and sign-in
  are encrypted on your PC. Choose a live or upcoming broadcast on the YouTube page; Stream Studio uses it
  for chat, viewer counts and title changes. The broadcast must already use the stream key you send to
  YouTube. Disconnect on the YouTube page to remove the local sign-in.
- **YouTube:** YouTube Studio → Create → Go live → Stream → copy the stream key. The secure server
  `rtmps://a.rtmps.youtube.com/live2` is filled in for you (versions before 0.8.0 used
  `rtmp://a.rtmp.youtube.com/live2`, which isn't secure; 0.8.0 switches it once by itself).
- **Kick:** Kick Creator Dashboard → Settings → Stream URL & Key. Kick's Stream URL starts with
  `rtmps://`, a secure connection.
- **Custom:** any other platform that gives you an RTMP or RTMPS server URL and a stream key. If it
  offers both, use the one that starts with `rtmps://`: it's a secure connection. A server that starts with
  `rtmp://` and isn't on your own PC or home network gets the "This server isn't secure" warning, because
  people on the same network could see your stream key. Check that it takes your
  [stream quality](#stream-quality), like 1080p at 60 frames a second.
- **Changing a server:** each platform's server is under **Advanced** on its card on Go Live. Twitch's
  and YouTube's have **Reset to default**.

### Upload speed

Every platform needs its own copy of your stream, so your upload speed has to cover all of them. The Go
Live page shows an estimate (for example, 6 Mbps to Twitch plus 6 Mbps to TikTok is about 12 Mbps).
Keep it under about 75% of your measured upload speed.

## Your viewers and stream title

Once you connect Twitch, Stream Studio shows how many people are watching you on Twitch while you're live,
and changes your Twitch stream title for you. Other platforms aren't built yet: see
[Other platforms](#other-platforms).

### Connect Twitch (once)

Open **Twitch** in the menu, under **Setup**, and click **Connect Twitch**. Stream Studio connects through its
own Twitch app, so there's nothing to register or paste first, and you only do it once:

1. Stream Studio shows a code in big letters. Click **Open Twitch**: Twitch opens with your code filled in
   (if it asks you to sign in, sign in as your channel). Check that Twitch shows the same code, then press
   **Activate**, then **Authorize**. You can also go to twitch.tv/activate yourself and type the code
   (**Copy code** copies it).
2. Come back to Stream Studio. It connects by itself a few seconds after you approve the code, and says
   **Connected as** your channel's name. The page says until when the code works. If it runs out, click
   **Connect Twitch** for a new one.

Stream Studio asks Twitch for one permission, to manage your broadcast settings, and only uses it to change your
title when you click **Update title**. Seeing your viewer count needs no permission, and chat keeps working
without signing in, as before. If you turn on [alerts](#alerts), Twitch also asks you to let Stream Studio
see what those alerts are about (like your new followers), and Stream Studio only ever reads them. The
[privacy notice](PRIVACY.md) lists everything Stream Studio sends to Twitch.

If the account you connected isn't the channel chat reads (**Twitch channel** on the **Chat overlay**
page), the Twitch page says so.

**Disconnect Twitch** on the Twitch page deletes your sign-in from this PC and takes it back on Twitch.
Connecting again only takes a code. You can also remove Stream Studio on Twitch, under **Connections** in
your Twitch settings.

If your sign-in runs out (for example, if you don't open Stream Studio for a month, or you removed it on
Twitch), the Twitch page, Go Live and **Stream title** say so in plain words: click **Connect Twitch
again** and approve a new code.

#### Use your own Twitch app (advanced)

Most people don't need this. If you'd rather connect through a Twitch app you registered yourself, open
**Advanced: use my own Twitch app instead** on the Twitch page. Twitch asks every app to have its own Client
ID, so you register one on Twitch's developer site. It's free and takes about 2 minutes:

1. **Turn on two-step login on Twitch**, if it isn't on yet: Twitch needs it before you can register an
   app. **Open Twitch security settings** opens
   [twitch.tv/settings/security](https://www.twitch.tv/settings/security). If you turn it on now, reload
   the developer site afterwards.
2. Click **Open the developer site**. Twitch's **Register Your Application** page opens in your browser. If
   it asks, log in with your Twitch account.
3. Fill in the form (the Twitch page has a **Copy** button for the first two):
   - **Name:** any name no other app on Twitch has. The page suggests your channel's name and "Stream
     Studio". If Twitch says it's taken, add a number.
   - **OAuth Redirect URL:** `http://localhost`. Paste it, then press **Add**. Twitch needs one, but this
     sign-in doesn't use it.
   - **Category:** **Broadcaster Suite**. If it isn't in the list, pick **Other**.
   - **Client Type:** **Public**. This one matters: Twitch can't change it later.
4. Tick **I'm not a robot**, then press **Create**.
5. Press **Manage** next to your new app, and copy the **Client ID**: a long line of small letters and
   numbers. You don't need the Client Secret.
6. Back in Stream Studio, paste it under **Paste the Client ID here** (or click **Paste**), then click
   **Connect Twitch**. If it doesn't look like a Client ID, the page says so before anything is sent.
7. Approve the code on Twitch, like in the steps above.

Your Client ID isn't a password: it only says which app is asking, so it's saved in your settings.
Disconnecting keeps it saved, so connecting again only takes a code. To go back to Stream Studio's own
app, disconnect, then click **Use Stream Studio's app instead**. Twitch's rules say an app's Client ID
belongs to that one app: if you build your own copy of Stream Studio, see
[Your own Twitch app](#your-own-twitch-app).

### See your viewer count

While you're live with Twitch connected, your viewer count shows:

- on **Go Live**, under your live status, like **37 viewers on Twitch**;
- under the live pill at the top of the sidebar, so you see it on every page, like **37 viewers**;
- small at the top of the [chat window over your game](#chat-window-over-your-game), like **37 viewers**.

Twitch updates the number about once a minute, so Stream Studio asks about once a minute too, and the chat
window only changes when the number does. Right after you go live, it says **Starting…** until Twitch lists
your stream, which can take a minute or two. If Twitch still doesn't list it after 5 minutes, Go Live says
**Twitch doesn't show you live yet**: check that Twitch is turned on under **Platforms** and that its
stream key is right. If Stream Studio can't reach Twitch for a while, Go Live says **Can't get Twitch
viewers right now**, and it keeps trying.

Stream Studio only asks Twitch for your viewer count while you're live, and for a minute after your stream
stops in case it's only reconnecting: the same times your [sound keys](#sound-keys) work. Testing your
sound keys doesn't count.

The viewer count is only for you: it's never on stream. The chat window only shows it while Windows leaves
the chat window out of screen captures, so it can't reach your stream through a capture of your whole
screen.

When Twitch isn't connected, Go Live shows a small **Connect Twitch to see viewers** link instead, and the
chat window shows nothing extra.

### Change your stream title

**Stream title** on Go Live, just under **Go live**, shows your title on Twitch now, even when you aren't
live.

1. Type your new title in the box. The counter under it shows how many characters you've used: Twitch
   takes up to 140.
2. Click **Update title**. Stream Studio changes only your title on Twitch (nothing else about your
   channel), reads it back from Twitch, and says **Updated on Twitch ✓**.

It works whether you're live or not, and the change shows on Twitch right away. **Reload** gets your title
from Twitch again, and replaces what you typed. If the title can't be changed, it says why in plain words:
Twitch isn't connected yet, your sign-in ran out (click **Connect Twitch again**), Twitch said no to that
title (with Twitch's reason), Twitch is busy, or Stream Studio couldn't reach Twitch (check your internet).

Titles are plain text on one line: a line break becomes a space, other hidden characters are left out, and
spaces at the start and end are trimmed. Emoji are fine, but most count as two characters in the counter, so
a title with emoji fits a little less than 140.

### Other platforms

Twitch, Kick and the selected YouTube broadcast are supported. For each other platform you've turned on, **Stream title** on Go Live says so
in one short line:

- **TikTok** doesn't let apps change your title or see your viewers. Set your TikTok title in TikTok LIVE
  Producer when you get today's key.
- **Custom** platforms aren't built in.

## Studio: change what viewers see

**Studio**, second in the sidebar, is where you change your stream. The video engine (or your own OBS)
does the video work in the background, but you make your changes here.

### What viewers see

The big picture is what's sent to your platforms. With the built-in engine it's smooth, about 30
frames a second; with your own OBS it's updated a few times a second. It's marked **LIVE** when at
least one platform is getting your stream, and **Not live** when only you can see it. It's light on
your PC and never holds up your stream: it pauses while Stream Studio is minimized or you're on another
page (and with your own OBS, it slows down by itself if OBS is busy). Go Live shows the same picture.

### Scenes

A scene is one layout of your stream, like "Just Chatting" or "Gaming". Each scene is a big tile with a
small picture of it. You can show a scene immediately or select an off-air scene for editing.

- Click a tile to show that scene. Click the showing scene again to show a blank picture, even while
  live. Click a scene to show it again. The scene viewers see has a green border and says **Showing**,
  or a red border and **On air** when you're live. Global audio can still be heard while the picture is blank.
- Press **Edit** below a tile to select that scene without changing what viewers see. The selected tile has a purple ring, a check mark and
  **Selected** under its name. The picture and **What's in "…"** show the selected scene so you can
  change it. Until you show it, viewers don't see it, and the picture says **Editing "…"** above it.
- To show the selected scene to viewers, press **Show to viewers** in the bar under the tiles.
  If Studio Mode is on in your own OBS, this still switches straight away.
- **New scene** adds an empty scene. **Rename**, **Duplicate** and **Delete** in the bar under the
  tiles work on the selected scene, and the pencil at the top left of a tile renames that scene. Delete
  asks first and can be undone. You can't delete the scene viewers are seeing, or your only scene:
  Delete is greyed out and the bar says why. To delete the scene viewers see, show another scene
  first.
- The smaller scene tiles on **Go Live** and **Record** work the same way.
- With the built-in engine, **Bring my changes over from OBS** and **Copy from Streamlabs** (if
  Streamlabs is on this PC) sit next to **New scene**. See
  [Bring my changes over from OBS](#bring-my-changes-over-from-obs) and
  [Copy from Streamlabs](#copy-from-streamlabs).

### What's in a scene

The **What's in "…"** list shows everything in the scene, each with an icon and a name. Things higher
in the list are in front.

- The eye shows or hides something, and the lock stops it being moved by accident.
- Click a row for **Move up**, **Move down**, **Rename**, **Settings**, **Effects…** and **Remove**.
  Remove asks first. If no other scene uses that thing, it's deleted, but you can undo that straight
  after.
- **Add something you already have** puts something from another scene into this one. It's the same
  thing in both scenes, so changing its settings changes it everywhere.
- If a camera can't be found (it's unplugged, or a different camera was remembered), its row says
  **Camera not found: pick your camera**. Click it, choose your camera and click **Save**.
- If another app is using your camera or capture card, its row says **Camera in use** (or **Capture
  card in use**) with a **Try again** button. See
  [When another app has your camera](#when-another-app-has-your-camera).
- **Settings** has simple forms for cameras and capture cards (which device and picture size, plus
  their sound and picture settings with the built-in engine), screens, windows, games, pictures,
  videos, text (words, font, size, colour and outline), web pages and sounds. With the built-in
  engine, **More settings** at the bottom has every other setting, for every kind of source, so you
  never need OBS for them. With your own OBS, **Open in OBS** brings OBS to the front with that
  thing's settings open.
- **Effects…** adds a green screen, crop, colour correction, makeup and more (see [Effects](#effects)).

### Add a source

**Add a source** asks "What do you want to add?":

| | |
|---|---|
| **Camera and screen** | **Camera** (a webcam, camera or capture card), **Whole screen**, **A window or app**, **Game** |
| **Pictures, text and web** | **Picture** (from your media or your PC), **Video file**, **Text**, **Web page**, **Stream Studio overlay** |
| **Sound** | **Microphone**, **Desktop audio**, **App audio** (just one app's sound) |

Pick your camera, screen, window, game or mic from a list and give it a name. Stream Studio puts it
somewhere sensible: a camera goes in a small box in the bottom-right corner, a screen, window, game or
video is fitted to the picture, and a picture or text goes in the middle. New things go just under the
Stream Studio overlay, so your stickers, goals, timers and text stay in front of them (use **Move up**
if you want something in front of the overlay). **Put it in every scene** adds it to all your scenes at
once (it's ticked for sounds, so you're heard whichever scene is on). Pictures from your media library
are copied to `%APPDATA%\StreamStudio\obs-pictures`, so your scenes can still show them if you delete
them from the library.

Camera setup always starts with **Turn camera on** off. You must turn that switch on yourself, turn on
**Camera** on the **Go Live** page, or press the eye in **What's in "…"** before the camera can appear.
That choice prevents a camera from coming on automatically when Stream Studio starts or reconnects.

If a scene doesn't have the Stream Studio overlay, Studio offers **Add the overlay to every scene**, so
your stickers, goals, timers and text show up whichever scene is on. A text you've set to certain scenes
only shows in those (see [Text & banners](#text--banners)).

### Games

**Game** shows your game smoothly, the way OBS's and Streamlabs' game capture do, and only the game:
pop-ups and other windows on top of it aren't shown.

- Start your game first to pick it from the **Which game** list, or leave it on **Any full-screen game
  (recommended)**, which shows whichever game is full screen.
- Some games block capture, which is common with anti-cheat. The game's row then says **Game blocks
  capture**, and Stream Studio offers **Show the game's window instead** or **Show your whole screen
  instead** (or **Not now**).
- **Games with anti-cheat.** Game capture puts OBS's own helper file into the game, and some anti-cheat
  doesn't allow any program to do that. Before you stream a game with strict anti-cheat (online shooters are
  the usual ones), check [OBS's game capture troubleshooting page](https://obsproject.com/kb/game-capture-troubleshooting).
  If you aren't sure, use **A window or app** or your whole screen: they don't put anything into the game.
  Stream Studio can't promise that a game's anti-cheat accepts any capture program.
- A few games that use Vulkan graphics may show up black. If yours does, add it with **A window or
  app** instead. (Stream Studio only says this when OBS or Streamlabs hasn't set up Vulkan game capture
  on your PC; it never changes Windows' Vulkan settings itself.)
- If you updated from 0.3, Stream Studio fetches game capture's files (about 1 MB) by itself the next
  time the video engine starts. If that didn't work (for example, with no internet), **Game** says so:
  click **Get it now**. The video engine then restarts, which takes a few seconds.

Game capture puts a small helper into the game, and that helper lives in
`C:\ProgramData\obs-studio-hook`, which OBS and Streamlabs use too. Stream Studio treats that folder
exactly like OBS does: it only copies its helper there when it's newer than the one already there, and
it never deletes or downgrades anything.

### Cameras and capture cards

A capture card (like an AVerMedia or an Elgato) is added with **Camera**, like a webcam. With the
built-in engine, **Add a source** and **Settings** also have its sound and picture:

- **Sound:** **Use the device's own sound** (for a capture card, that's the sound of your console or
  PC) or **Use a different sound device**. The sound shows up under [Sound](#sound) with mute, volume,
  **Hear it in my headphones** and sound effects.
- **Picture:** the picture size, **Frame rate** (**Match the stream** is best) and **Video format**.
- **Buffering** is **Off** for capture cards, which keeps the picture and sound in sync. (Leaving it on
  can add a delay of almost a second, and the sound can start lagging.)
- **Keep running when hidden** switches scenes faster, and **Flip upside down** turns the picture the
  right way up.
- If an HDR console or PC feeds the card and the picture looks washed out, turn HDR off on that
  device, or use the card's own HDR tone mapping.
- **Advanced colour** has the colour space and colour range, in case the colours look off.

Every camera scene item starts off when Stream Studio connects to its video engine. After that, camera
visibility changes only when you use a switch or eye yourself. The **Camera** switch on **Go Live**
changes all camera sources in the scene viewers are seeing; the eyes in Studio let you control them
one at a time.

### Effects

**Effects…** on anything in a scene (or the wand next to a sound under [Sound](#sound)) opens
**Effects for "…"**. The picture updates while you change things, and your effects are saved with your
scenes.

- **Video effects:** **Green screen**, **Crop / pad**, **Colour correction**, **Scale / aspect ratio**,
  **Sharpen**, **Luma key**, **Image mask / blend** and, with the built-in video engine,
  **Makeup and touch-up** (see [Makeup and touch-up](#makeup-and-touch-up)).
- **Sound effects:** **Remove background noise**, **Noise gate**, **Gain**, **Compressor**,
  **Limiter**, **Expander** and **3-band EQ**.
- Click an **Add …** button (like **Add Green screen**) to add one. Each effect can be turned **On** or
  **Off**, moved **Up** or **Down** (effects higher in the list happen first) and removed. Click an
  effect to change its settings; **More settings** has every setting it has.
- **Green screen** removes a green (or blue, magenta or any other) background behind you. Pick the
  **Key colour**, then adjust **Similarity** (how much of the background goes), **Smoothness** (softer
  edges) and **Key colour spill reduction** (removes the green glow around you).

### Makeup and touch-up

**Makeup and touch-up** smooths and evens out your skin, adds makeup and follows your face as you
move. Your viewers see it, your recordings have it and so does the live picture in Studio. It needs
Stream Studio's own video engine (with [your own OBS](#my-own-obs-advanced), the **Effects** window
says so). It all happens on this PC and nothing is sent anywhere. It only finds where faces are: it
never tries to work out who anyone is.

- **Add it:** open **Effects…** on your camera and click **Add Makeup and touch-up**. It starts with a
  light **Natural** look. A camera has one at most, because a second one would follow every face twice.
- **From Go Live or Record:** while a camera is in the picture, the **Makeup and touch-up** card lists
  your cameras, each with a **Makeup** switch and **Adjust…**. Switching it off keeps your look, so
  it's ready next time. Switching it on for a camera that doesn't have it yet adds it with the
  **Natural** look. **Adjust…** opens every setting.
- **Show without** shows your picture without makeup so you can compare, and **Show makeup again**
  brings it back. Your settings stay as they are. The picture beside the settings updates as you
  change them.
- **Ready-made looks:** **Natural**, **Soft glow**, **Fresh face**, **Everyday**, **Glam**,
  **Bold lip**, **Night out**, **Matte & clean** and **Studio**. Each one replaces the whole look, and
  **Undo** brings back what you had before.
- **Strength of the whole look** (under **Overall**) turns everything up or down at once without
  changing any single setting. At 0% nothing changes. It also turns the shine, lip liner, sparkle and
  skin warmth up and down, but not how big or thick anything is.
- **Who gets makeup** (also under **Overall**): **Everyone in the picture**, or **Just the main face**,
  the biggest one. The main face only changes when someone else is clearly bigger for half a second,
  so guests and people walking past stay as they are.
- **Touch-up** (tick the ones you want): **Smooth skin** (**Smoothing**, **Keep skin texture**),
  **Even out skin tone**, **Soft glow**, **Reduce shine**, **Under eyes** (**Brighten**, **Smooth**),
  **Eyes** (**Brighten whites**, **Sharpen**), **Whiten teeth** and **Skin warmth** (**Cooler to
  warmer**).
- **Makeup** (tick the ones you want): **Foundation** (**Colour**, **Coverage**), **Brow sides** (**Colour**,
  **Strength**: a tint on the skin at the sides of your eyebrows), **Blush**
  (**Colour**, **Strength**, **Size**, **Height**), **Contour** (**Colour**, **Strength**),
  **Highlight** (**Colour**, **Strength**, **Softness**: how gently it fades into the skin around it),
  **Lipstick** (**Colour**, **Strength**, **Finish**: **Matte**, **Satin**, **Gloss** or
  **Metallic**, then **Shine**, **Lip liner** with its own **Lip liner colour**, and **Fuller lips**), **Eyeshadow** (**Lid colour**, **Crease colour**,
  **Strength**, **Sparkle**, **Reach**, plus **Inner corner** and **Outer corner** with their own colours),
  **Eyeliner** (**Colour**, **Strength**, **Thickness**,
  **Wing** and **Wing angle**), **Lashes** (**Colour**, **Strength**, **Length**) and **Eyebrows** (**Colour**,
  **Strength**, **Thickness**).
- **Following your face** (a part you open) has **Keep it steady** (higher stops the makeup wobbling
  when you hold still, lower follows quick head movements more closely) and **How often it looks for
  your face** (4 to 30 times a second, 20 to start with: lower goes easier on your PC, higher keeps
  up better when you move around a lot). Blinks, small moves of your eyes, brows and lips and the
  start of a head movement are followed closely even with **Keep it steady** turned right up, and the
  eyes most closely of all. When your head tilts, the makeup tilts with it between one look and the
  next, and responds quickly when you start, stop or change direction. If your PC is busy, it uses
  a recent picture rather than working through old ones. **Keep makeup on during quick moves** (on to
  start with) shows your camera one camera picture later (about 33 ms for a 30 fps webcam), drawn with
  the look worked out from that very picture, so the makeup stays on your face however fast you move.
  While it's on, your microphones (and the camera's own sound) wait just as long, so your voice still
  matches your lips; that wait is never saved, so switching it off puts everything back as it was.
- **My looks:** **Save this look…** keeps your settings under a name (up to 100 looks). Click one to
  use it, or use its menu to **Rename…** or **Delete** it. **Save this look to a file…** and **Open a
  look from a file…** share a look as a small `.json` file.
- At the bottom, **Start again with Natural** and **Switch everything off**. Like picking a look or
  deleting one, they have an **Undo** that brings back what you had before.

Good to know:

- Makeup disappears as soon as a look at the picture can't find your face; it doesn't stay at your
  last position. Keep your face in view and well lit. It's made for faces
  that are fairly close to the camera, like yours at your desk. A small, far-away face may not be
  found.
- Makeup is hidden wherever a hand, a cup or a microphone covers your face. It checks about four times a
  second, so makeup can show on a very quick hand for a moment. Hair and glasses over your face don't hide it.
- It works on ordinary (SDR) pictures.
- It looks at the picture before it draws, so with **Keep makeup on during quick moves** switched off,
  makeup can trail a little behind a very quick move, like a fast head turn or a blink.
- It uses some of your PC's power while a face is in view (very little when there isn't one). If your
  stream or recording stutters, lower **How often it looks for your face**.

### Magic Mirror: try makeup on

**Magic Mirror** (in the sidebar) opens its own window, like the ReelForge editor does, for trying
makeup on in peace. It shows your camera large, with every makeup setting beside it: all the areas,
the ready-made looks and **My looks**. What you change shows straight away, and on your stream too
if that camera is on air.

- **Camera:** pick which camera to try makeup on. If it doesn't have **Makeup and touch-up** yet,
  **Try makeup on this camera** adds it with the light **Natural** look.
- **Show me like a mirror** flips the picture in this window only. Your viewers and recordings are never
  flipped.
- It needs Stream Studio's own video engine. Close the window when you're done.
### When another app has your camera

Only one app at a time can use a camera or capture card. If another app has it, its row in the scene
says **Camera in use** (or **Capture card in use**) and the message says "Your camera is being used by
another app." If OBS or Streamlabs is open, it says so. Close the camera in that app (or close the
app), then click **Try again**. Stream Studio never closes other apps for you.

If that app is TikTok LIVE Studio, show your camera there with the
[camera window](#camera-window-share-your-camera-with-tiktok-live-studio) instead, so both apps have it.

#### The same camera added twice

If one camera or capture card was added as several sources (for example “Capture card” and “Capture card 2”), only one of them can use it, and the others say it's in use. Studio then says so plainly and offers **Share “Capture card” in every scene**. One click points every scene at that one source, keeps each picture's place, size, crop, order, whether it's shown, its blend mode and (in the built-in engine) its scale filter and TikTok arrangement, and removes the extra source. **Undo** puts everything back.

Effects are never mixed. If the copies have different effects or settings, you pick whose set-up is kept (**Keep the set-up from “…”**); the others' effects are dropped, and Undo brings them back. A scene that shows both copies gets the shared source twice, and the new picture is in place before the old one goes, so viewers never see a gap. Nothing changes without your click, **Not now** is remembered for that camera, and it works in the built-in engine and with your own OBS.

Limits: a camera that's inside a group isn't offered for sharing (the note says why). Show and hide transitions can't be read, so they aren't carried over. With your own OBS, the scale filter and the TikTok arrangement can't be read either, so they aren't carried over.

### Move and resize

Turn on **Move and resize** above the picture, or pick something under **What's in this scene**. A
panel opens beside the picture with everything you can do to what you've selected. Right-click the
picture (or press the Menu key) for the same things.

On the picture:

- Click something to select it. **Ctrl+click** (or **Shift+click**) selects more than one, and
  **Ctrl+A** selects everything. **Esc** unselects.
- Drag to move. With **Snap into place** on, things snap to the edges and the middle of the picture
  and to each other, and a line shows where. Hold **Ctrl** while you drag to do the opposite for that
  drag.
- Drag a corner or an edge to resize. With **Keep its shape** on, it never looks squashed. Hold
  **Shift** while you drag to do the opposite.
- Hold **Alt** and drag an edge to crop it. This works on things set to **Free** (see below).
- The arrow keys move what's selected by 1 pixel. Hold **Shift** to move it by 10.

In the panel:

- **Layouts** put it in place in one click: **Fill**, **Fit**, **Center**, a small or medium box in a
  corner, **Left half**, **Right half** and **Keep it in the TikTok area**. Some are under
  **More layouts…**.
- **My layouts:** **Save as a layout…** saves where things are, so you can put them back later in one
  click, in this scene or another one with the same things. Its **…** button renames or deletes it.
- **Move to** puts one thing against an edge or in the middle. With several selected, **Line up**
  lines up their edges or middles, **Center** centers them as a group, and **Spread out** spaces three
  or more evenly across or down.
- **Turn and flip:** turn it right or left 90°, or flip it horizontally or vertically.
- **Front to back:** **Bring to front**, **Bring forward**, **Send backward** and **Send to back**.
- **How it fills its box:** **Free** (resizing changes the picture itself), **Fit** (all of it shows),
  **Fill** (it covers the box and the edges that spill over are cut off) or **Stretch**. With **Fit**,
  you also pick where it sits in its box. With **Fill**, you can usually pick which part stays in view.
- **Exact position and size** sets the left edge, top edge, width, height and turn, to the pixel.
- **Crop (cut off the edges)** trims each side. **Remove the crop** puts it back.
- **Reset to its original size** puts it back to its original size, with no turn, flip or crop.
- **Show TikTok area** marks the part of the picture TikTok's vertical video keeps, and tells you
  whether the selected thing is **Inside the TikTok area**.

Locked things can't be moved until you click **Unlock it**.

Keys, after you click the picture:

| Keys | What they do |
| --- | --- |
| Ctrl+A | Select everything |
| Ctrl+F | Fit to the whole picture |
| Ctrl+S | Stretch over the whole picture |
| Ctrl+D | Center |
| Ctrl+R | Reset to its original size |
| Ctrl+Home, Ctrl+End | Bring to front, send to back |
| Ctrl+↑, Ctrl+↓ | Bring forward, send backward |
| Arrow keys, Shift+arrow keys | Move by 1 pixel, by 10 pixels |
| Esc | Unselect |

**Undo** and **Redo**, at the top of the panel, cover every move, resize, crop and layout. They share one list of your last 100 changes, in the order you made them, so Undo always takes back the latest change, wherever you made it. A change you make after undoing clears Redo. The list is kept only while Stream Studio is open, and changes to the picture end when the video engine restarts. **Ctrl+Z** undoes, and
**Ctrl+Y** or **Ctrl+Shift+Z** redoes, anywhere in Stream Studio except while you're typing. Other
changes (settings, renames, removals, new sources and deleted scenes) can be put back with **Undo**
(or **Ctrl+Z**) for 15 seconds.

### Arrange TikTok's picture

With the built-in video engine, each scene can have its own tall picture for TikTok, so you decide
what TikTok viewers see. Twitch doesn't change.

1. Turn on **Move and resize**, then pick **TikTok** above the picture. The tall picture shows what
   TikTok viewers see.
2. Move and resize things the same way as on the Twitch picture. Anything you haven't moved here shows
   the middle of your Twitch picture.
3. To keep something off TikTok, select it and click **Hide on TikTok**. **Show on TikTok** brings it
   back. **Match Twitch** shows it as it is in the middle of your Twitch picture again.

Good to know:

- TikTok uses this picture when its card on Go Live is set to **Vertical (crop)**, and Settings →
  **Streaming** → **Encoder** is **Auto**, **NVIDIA** or **CPU**. Otherwise, the TikTok panel says
  what TikTok viewers see instead.
- Things stack in the same front-to-back order as on Twitch.
- **Hide on TikTok** works like a switch, so **Undo** doesn't cover it. Click **Show on TikTok** to
  bring it back.
- Chat boxes from other sites (like your Streamlabs chat box) are hidden on TikTok from the start,
  because TikTok's rules for going live don't allow chat from other sites. **Show on TikTok** shows one
  there anyway. See [Chat on TikTok](#chat-on-tiktok).
- Scenes with a group in them can't be arranged for TikTok yet. TikTok shows the middle of your Twitch
  picture for them.
- If TikTok's picture can't start when you go live, TikTok gets the middle of your Twitch picture for
  the rest of that stream, and Stream Studio tells you.
- With [your own OBS](#my-own-obs-advanced), there's no separate TikTok picture. **Show TikTok area**
  marks the part TikTok keeps, as before.

### When the video engine or OBS isn't ready

With the built-in engine, the pill at the top of the sidebar says how the video engine is doing:
**Video engine: Ready**, **Starting**, **Downloading**, **Not downloaded**, **Restarting** or **Not
working**. Click it to open Studio. If the engine ever stops unexpectedly, Stream Studio starts it again
by itself (see [If the video engine stops](#if-the-video-engine-stops)).

With your own OBS, Studio and Go Live tell you what's going on: **OBS is closed** (with **Start OBS**),
**Connecting to OBS…**, **OBS needs its password** or **Stream Studio can't find OBS**. If your OBS is
too old for something (for example the live picture or moving things), Studio says so and the rest
keeps working.

## Camera window: share your camera with TikTok LIVE Studio

Only one app at a time can use a camera, so Stream Studio and TikTok LIVE Studio (TikTok's own app for
going live from a PC) can't both have yours. The camera window gets around that. Stream Studio keeps your
camera and shows it in a window of its own, and TikTok LIVE Studio shows that window, the way it would
show a game. Twitch and TikTok both get your camera.

It works with the built-in video engine (see [The video engine](#the-video-engine)). With
[your own OBS](#my-own-obs-advanced), the **Camera window** page says so.

**Pop it out** with **Pop out camera window** on the **Camera window** page (in the menu, below
**Studio**), or right-click the Stream Studio icon next to the clock and choose **Pop out camera
window**. The window is called **Stream Studio camera**. The first time, it opens in the middle of your
main screen.

**Show it in TikTok LIVE Studio:**

1. Pop out the camera window and leave it open while you're live.
2. In TikTok LIVE Studio, add a **Window capture** source.
3. Pick **Stream Studio camera** as its window. It may be listed as
   `[StreamStudio.exe]: Stream Studio camera`. If there's a **Capture cursor** box, untick it, so your
   mouse pointer never shows on TikTok.
4. Don't add your camera in TikTok LIVE Studio as well: it would take the camera away from Stream
   Studio. If you already did, remove it there, then press **Try again** on the **Camera window** page.

The **Camera window** page also has:

- **What it shows:** one of your cameras, by its name in Stream Studio, or **Everything viewers see**,
  your whole stream with your scenes, alerts and overlays, the same picture Twitch gets. A camera shows
  with its effects, like a green screen. The parts a green screen takes away show black.
- **Size:** **Small**, **Medium** or **Large** (640, 1280 or 1920 pixels wide, or as much as fits on its
  screen). You can also drag the window's edges, and the picture keeps its shape. A bigger window looks
  sharper on TikTok, because TikTok LIVE Studio shows it at the size it is on your screen.
- **Close camera window** and **Bring to front**, while it's open.
- A line that says how it's doing, like **Showing “Camera”.** When it can't show your camera, the line
  says why and what to do, like "Another app is using your camera, so Stream Studio can't show it."

Good to know:

- Keep it open while you're live. It has no minimize button, because a minimized window gives TikTok
  LIVE Studio nothing to show. Other windows, like your game, can cover it, and TikTok LIVE Studio still
  shows it.
- It's a normal window: it's on the taskbar, it never takes the keyboard from your game when it opens,
  and **×** (or **Alt+F4**) closes it.
- It remembers where you put it, its size, what it shows and whether it was open. If it was open when you
  quit Stream Studio, it opens again next time, with the same name, so TikTok LIVE Studio can find it
  again.
- Your camera keeps running for the camera window even when it isn't in the scene you're showing. When
  there's nothing to show, the window is black.
- It shows about 30 pictures a second, drawn at the window's size, so it's light on your PC.
- TikTok LIVE Studio needs to see it, so unlike the [chat window](#chat-window-over-your-game), it isn't
  left out of captures of your whole screen. If a scene shows your whole screen, keep the camera window on
  another screen, or behind your game.

## Chat

Stream Studio reads Twitch, Kick and YouTube chat in the app. It can show Twitch chat on stream; Kick
and YouTube chat stay off the on-stream picture. Chat is read-only. Twitch chat doesn't require a sign-in:
type your channel name
in **Twitch channel** on the **Chat overlay** page. You don't need the chat box on stream to read chat
in Studio.

To stay light on your PC, Stream Studio reads chat only while something shows it (the chat in Studio,
the [chat window over your game](#chat-window-over-your-game), the **Chat overlay** page or the chat box
on stream), and stops a minute after. It keeps only the newest 100 messages.

### Chat in Studio

**Chat** is beside the picture in Studio (under it in a small window), so it never covers what viewers
see.

- The newest message is at the bottom. Each one has the logo of the platform it came from, then the
  person's badges, name (in their colour) and message, with emotes.
- Scroll up to read back: chat stays where you are, and a button like **3 new messages** takes you back
  to the newest.
- Click **Chat** to fold it away, and again to open it. While it's folded, Stream Studio stops reading
  chat for it. If the chat box on stream is on, the title counts what's new (like **Chat · 3 new**).
- Deleted messages, timeouts, bans and cleared chat disappear here too, as on stream. The filters on the
  **Chat overlay** page (commands, bots and blocked users) apply here as well.
- With the keyboard, Tab to the messages and use the arrow keys to scroll. A screen reader says when
  chat connects or needs attention, and doesn't read out each message.

**Chat from other platforms.** For each platform you go live on whose chat Stream Studio can't read,
**Chat** says so once, in plain words, with **×** to hide the note. It never shows on stream. For TikTok:
"TikTok comments can't show here, because TikTok doesn't let apps read them yet. You can read them in
the TikTok app." Kick chat can be read with a separately configured private relay. For YouTube, connect
your account and choose a live or upcoming broadcast on the **YouTube** page. Chat checks for new messages
no more often than every 30 seconds, and uses your Google project's API quota while chat is being read.

### Chat window over your game

Read your Twitch chat while you play, without leaving your game. The chat window is a small window that
stays on top of your game, with the same chat as [the chat in Studio](#chat-in-studio): the same
messages, emotes, name colours and badges, and the same filters from the **Chat overlay** page. Deleted
messages, timeouts, bans and cleared chat disappear here too.

**Open it** with **Open chat window** at the top of the chat in Studio, or under **Live chat in the app**
on the **Chat overlay** page. You can also right-click the Stream Studio icon next to the clock and
choose **Open chat window**. It opens unlocked, so you can put it where you want it. The first time, it's
on the right side of your main screen.

**Locked** (while you play):

- Only the chat shows: no frame and no buttons.
- Your clicks and the mouse wheel go straight through it to your game, so it never blocks you.
- It never takes the keyboard from your game: not when it opens, when a message comes in, or when you
  lock, unlock, move or resize it. It isn't on the taskbar or in Alt+Tab.

**Unlocked** (press **Ctrl+Alt+C**, or click **Unlock chat window** next to **Close chat window** on the
chat in Studio or the **Chat overlay** page, or right-click the Stream Studio icon next to the clock and
choose **Unlock chat window**):

- Drag it anywhere to move it, even to another screen, and drag an edge or corner to resize it.
- Scroll up to read back through recent chat. It stays where you are, and a button like
  **3 new messages** takes you back down.
- The bar on top has **Lock**, **Background** (how dark it is behind the words, from clear to almost
  black; it starts at 40 %), **Text size** with **A−** and **A+** for the size of the words, and **×** to
  close it. Everything on it fits even when the chat window is as narrow as it goes.

Press **Ctrl+Alt+C** again, click **Lock**, or click **Lock chat window** in Stream Studio, to lock it. It
goes back to the newest message.

- New messages come in at the bottom. Older ones stay until newer ones push them off the top: they never
  fade away.
- If chat isn't coming in, one short line says why, like "Chat isn't set up yet. Add your Twitch channel
  name on Stream Studio's Chat overlay page."
- It only opens when you open it, never by itself when a game starts or you go live.
- While you're live with Twitch connected, your viewer count shows small at the top, like **37 viewers**
  (see [See your viewer count](#see-your-viewer-count)). It only changes when the number does.
- It remembers where you put it, its size, how dark it is, the size of the words and whether it was
  locked. If it was open when you quit Stream Studio, it opens in the same place next time; if you closed
  it, it stays closed. If its screen isn't there any more, it goes back to the right side of your main
  screen, so it never opens where you can't see it.
- While it's open, Stream Studio keeps reading chat for it, even with the chat in Studio folded away or
  Stream Studio minimized or in the tray.
- Closing Stream Studio closes the chat window too. While you play, minimize Stream Studio instead of
  closing it (or set Settings → **App** → **When I close the window** to **Keep it running in the
  tray**). The chat in Studio reminds you while the chat window is open.

**Your game.** The chat window shows over games set to **Fullscreen (Windowed)** or **Windowed**. In World
of Warcraft, that's **Display Mode** in the game's Graphics options; other games may call Fullscreen
(Windowed) "borderless". A game in exclusive full screen can cover it. Stream Studio never touches your
game, reads it or changes it: the chat window is just a window on top, like any other.

**Viewers don't see it.** Game capture and window capture, which your scenes use to show your game, only
show that game or window, never windows on top of it. Stream Studio also asks Windows to leave the chat
window out of captures of your whole screen (display capture) and out of screenshots.

If Windows can't leave it out, and a scene shows the whole screen the chat window is on, a note on the chat
in Studio and on the **Chat overlay** page says: "Viewers can see the chat window, because a scene shows
the whole screen it's on. Game capture and window capture leave it out." Then move the chat window to
another screen, or show your game with game capture or window capture instead. To stop seeing that note,
click **×** next to it on the chat in Studio, or **Hide this note** on the **Chat overlay** page.

Good to know:

- Emoji show in one colour here, not in full colour.
- To scroll with the mouse wheel while it's unlocked, **Scroll inactive windows when I hover over them**
  must be on in Windows Settings → Bluetooth & devices → Mouse. It's on unless you turned it off.
- **Ctrl+Alt+C** works anywhere, even in your game, while the chat window is open. Stream Studio only
  takes those keys while it's open, so other apps can use them the rest of the time. While it's closed,
  the shortcut does nothing: open the chat window with **Open chat window**. To change the shortcut, go
  to the **Shortcuts** page. If another app already uses it, that page says so: pick another key there.
  If the shortcut can't be used when you open the chat window, a Windows notification tells you how else
  to unlock it, and so does the bar on top of the chat window.

### Chat on stream

The **Chat overlay** page puts your Twitch chat on stream, as part of the
[Stream Studio overlay](#stream-tools): turn on **Turn on chat overlay** and **Show on stream**, then
place the chat box on the stage. Each message has the Twitch logo, so viewers know where it's from.
To hide the logo on stream, untick **Show the Twitch logo next to each message on stream** under
**Look**. **Send a test message** shows a made-up message in the preview here, never on stream.

### Chat on TikTok

Each platform's picture shows only its own chat. TikTok's rules for going live don't allow chat from
other sites, so Twitch chat stays off your TikTok picture. Twitch shows chat as before.

With the built-in video engine, when TikTok gets its own picture (its card on Go Live is set to
**Vertical (crop)**, and Settings → **Streaming** → **Encoder** is **Auto**, **NVIDIA** or **CPU**):

- The chat box from the **Chat overlay** page is left out of TikTok's picture, wherever you put it.
  The rest of the overlay (stickers, goals, timers and so on) still shows on TikTok.
- Streamlabs chat boxes in your scenes are hidden on TikTok.
- This works in every scene: scenes with their own TikTok layout, scenes without one (where TikTok shows
  the middle of your Twitch picture) and scenes shown inside other scenes.
- To show the chat box on TikTok anyway, tick **Also show on TikTok** on the **Chat overlay** page. For a
  Streamlabs chat box, turn on **Move and resize** in Studio, pick **TikTok** above the picture, select
  the chat box and click **Show on TikTok**. Either way, Go Live reminds you that TikTok's rules for going
  live don't allow chat from other sites.

Go Live tells you before you go live whenever Twitch chat would still reach TikTok:

- TikTok is set to **Vertical (fit)** or **Landscape (as-is)**: TikTok gets your whole Twitch picture,
  with its chat.
- The encoder is **Intel** or **AMD**: TikTok shows the middle of your Twitch picture, so a chat box in
  the middle shows there. Keep chat boxes near the left or right edge, or pick **Auto**, **NVIDIA** or
  **CPU**.
- With [your own OBS](#my-own-obs-advanced), Stream Studio can't change OBS's picture. Keep chat boxes
  near the left or right edge, outside the TikTok area.

YouTube, Kick and custom platforms set to **Landscape (as-is)** or **Vertical (fit)** get your Twitch
picture, so Twitch chat on it shows there too. Set to **Vertical (crop)**, they share TikTok's picture,
without Twitch chat. With an **Intel** or **AMD** encoder, or your own OBS, they show the middle of your
Twitch picture instead, so chat in the middle shows there. Go Live says which ones.

Good to know:

- When you move or resize the chat box, TikTok's picture follows a moment later.
- Where the chat box is, the rest of the Stream Studio overlay (like a sticker on top of it) is left out
  of TikTok's picture too.
- Stream Studio knows a Streamlabs chat box by its Streamlabs address. If you use a chat box from
  another service, hide it on TikTok yourself: select it on TikTok's picture and click **Hide on
  TikTok**.
- If TikTok's picture can't start when you go live, TikTok gets the middle of your Twitch picture, with
  any chat in it, for the rest of that stream. Stream Studio tells you when that happens.

## Sound

The **Sound** panel on Studio shows everything viewers can hear: your mic, desktop audio, the Stream
Studio overlay (your soundboard) and any other sound in your scenes, such as an alerts web page.

- The bars show how loud each sound is right now. Keep your voice mostly in the green and yellow: red
  means it's too loud and may crackle.
- Drag a slider to make something quieter or louder, or press **Mute** to switch it off for viewers.
- The gear next to a mic or desktop audio picks which microphone, or which speakers or headphones, it
  takes sound from. With the built-in engine, **Desktop audio** and **Mic** are always there, whichever
  scene is on, like in OBS.
- A camera or capture card that uses its own sound shows up here too, under its own name, with the same
  mute, volume and **Hear it in my headphones** controls.
- The wand next to a sound opens its [Effects](#effects), like **Remove background noise**, **Noise
  gate** or **Compressor**.
- **Hear it in my headphones** lets you hear it too. With the built-in engine, **Your headphones**
  under the mixer picks where those sounds play (**Windows default** follows the speakers or headphones
  Windows uses). It never changes what viewers hear.
- If a sound is set to play only in your headphones, the mixer warns that viewers can't hear it.
  **Let viewers hear it too** puts it back on stream (you keep hearing it).
- For a mic, **Remove background noise** filters out fans, keyboard clicks and hum, and **Cut out quiet
  sounds** switches the mic off while you aren't talking. Turning them off never deletes anything.
- **Not on stream now** means that sound isn't in the scene viewers are seeing, so they can't hear it.
- **Main mic** marks the mic the mic shortcut mutes. If you have more than one mic, choose it with
  **Use for the mic shortcut**.

Set a **Mute/unmute mic** shortcut on the **Shortcuts** page (see
[Shortcuts and Stream Deck](#shortcuts-and-stream-deck)). It works anywhere, even while you're in a game.

Go Live shows a smaller version with your main mic and the sounds viewers can hear. **All sound
settings** opens the full panel on Studio. The level bars only run while one of these panels is on
screen.

## Stream quality

**Stream quality**, at the bottom of Studio and in Settings, shows what's sent now in plain words
(picture size, frames a second, bitrate, keyframes and encoder). It warns you about anything Twitch or
TikTok don't like, such as a keyframe only every 8 seconds, which can make your stream buffer or start
slowly for viewers.

Choose a quality:

| Quality | What's sent | Good for |
|---|---|---|
| **Recommended** | 1080p, 30 frames a second, 6000 kbps | A sharp, steady picture for most streams. |
| **Sharp and smooth** | 1080p, 60 frames a second, 6000 kbps | Games, with a graphics card. The best Twitch takes from Stream Studio. |
| **Smooth motion** | 720p, 60 frames a second, 4500 kbps | Smoother movement in fast games. |
| **Light** | 720p, 30 frames a second, 3000 kbps | Slower internet or a busy PC. |

Every quality uses a steady bitrate (CBR), a keyframe every 2 seconds (what Twitch and TikTok ask for)
and H.264 video. The built-in engine uses your NVIDIA graphics card's encoder (NVENC) when there is
one, and your processor (x264) otherwise, and sends AAC sound at 160 kbps (48 kHz stereo). Your own OBS
uses your graphics card's encoder when it has one (NVIDIA NVENC on most gaming PCs).

**Sharp and smooth** is the most work for your PC. A graphics card makes it easily, so when yours makes
the video, it's marked **Best fit**. When your processor (x264) makes it, it's marked **Your PC may not
keep up**: while you play, the stream can stutter. Stream Studio says so again before you confirm and
while it's in use. If it stutters, pick **Recommended** or **Smooth motion**. Stream Studio never
changes your quality by itself: it stays as it is until you pick another one.

**Why not 1440p?** OBS and Streamlabs can send Twitch more than 1080p at 60 frames a second with
Twitch's Enhanced Broadcasting, which only works in apps Twitch supports. Stream Studio sends Twitch one
video, and the best Twitch takes that way is 1080p at 60 frames a second and 6000 kbps
([Twitch's broadcasting guidelines](https://help.twitch.tv/s/article/broadcasting-guidelines)).

Stream Studio first lists exactly what will change and asks you to confirm. With the built-in engine
that's all: the engine uses the new quality straight away, and nothing else changes. With your own
OBS, it then:

1. backs up OBS's settings to `%APPDATA%\StreamStudio\obs-backups`,
2. sets the picture size and frames a second,
3. closes OBS the normal way, saves the encoder settings (bitrate, CBR and keyframes) into OBS's
   settings files and opens OBS again in the background. Your scenes and sources stay as they are. If
   OBS is in Simple output mode, it's switched to Advanced, because Simple mode can't send a keyframe
   every 2 seconds to Stream Studio.

**Put back my old settings** (with your own OBS) undoes it in one click. Quality never changes while
you're live or recording, and with your own OBS it can only be changed when OBS is on this PC.

Twitch's rules say Twitch must get the same or better quality than the other platforms
([Twitch's simulcasting guidelines](https://help.twitch.tv/s/article/simulcasting-guidelines)). Stream
Studio passes your video to Twitch unchanged, and:

- **TikTok's picture** is 1080×1920 at **Best**, or 720×1280 at **Light** or while Twitch gets less
  than 1080p. At **Best** it has as many frames a second as Twitch, up to 60: TikTok's own LIVE app
  goes up to 60, and suggests 1080p at 60 for games
  ([TikTok LIVE Studio help](https://www.tiktok.com/live/studio/help/article/Enhance-visuals/Adjust-LIVE-quality-for-smooth-and-clear-video)).
  At **Light** it has 30 with **Vertical (crop)**. With your own OBS, TikTok gets **Light** while
  Twitch gets less than 1080p, as before. Its bitrate is up to 6000 kbps at **Best** and 3000 at
  **Light**, and never more than Twitch's.
- **YouTube, Kick and custom platforms** set to **Landscape (as-is)** get Twitch's video unchanged.
  YouTube takes 1080p at 60 frames a second from 6000 kbps and recommends more, so YouTube Studio may
  say the bitrate is low; the stream still works
  ([YouTube's encoder settings](https://support.google.com/youtube/answer/2853702)). Kick takes up to
  1080p, 60 frames a second and 8000 kbps
  ([Kick's help](https://help.kick.com/en/articles/7066931-how-to-stream-on-kick-com)). For a custom
  platform, check what it takes.
- None of the qualities sends more than 60 frames a second. If you set your own OBS higher yourself,
  TikTok gets the same frames a second as Twitch.

## Shortcuts and Stream Deck

The **Shortcuts** page (under **Setup** in the sidebar) gives a key to anything you do often. The keys
work anywhere, even in a game or with Stream Studio hidden in the tray. Click the box next to an action
and press the keys you want, such as Ctrl+Alt+1. While it's listening, Escape cancels and Backspace
clears the key; the **×** next to the box clears it too. **Lock/unlock chat window** starts as
**Ctrl+Alt+C**; the others start empty.

| Card | What the keys do |
|---|---|
| **Going live** | **Go live** starts your stream. **Stop streaming** stops it straight away, without asking, so give it a key you won't press by mistake. |
| **Recording videos** | **Start/stop recording**, **Pause/resume recording** and **Mark this moment** control a recording made on the Record page, without going live (built-in video engine only). A key pressed when it can't do anything explains why in a notification. |
| **Sound, screen and chat** | **Mute/unmute mic**, **Stop all sounds**, **Clear screen** (hides the Starting soon, Be right back or Ending screen) and **Lock/unlock chat window** (it works while the [chat window over your game](#chat-window-over-your-game) is open, and does nothing while it's closed). If you have more than one mic, choose which one the mic key mutes in Studio, under **Sound**. |
| **Scenes** | One key per scene. Each key switches straight to its scene, so viewers see it at once. |
| **Show or hide** | One key for each thing in a scene, grouped by scene. Press it once to hide that thing, and again to show it. |
| **Other shortcuts** | Sounds, stickers, text and screens can have keys too. Set them on their own pages; this card lists them. A sound's key works while you're live, or while you test your keys (see [Sound keys](#sound-keys)). |

Scene and show-or-hide keys work while the video engine (or your own OBS) is running. They follow a
scene or source when you rename it in Studio. Sound keys work while you're live, or while you test them
with **Test keys** on the **Soundboard** page; the rest of the time, your game and other apps get those
keys. All the other keys work all the time.

### Use them from a Stream Deck

The Elgato Stream Deck can press these keys for you, so every button works even with Stream Studio in
the background:

1. In the Stream Deck app, drag **Hotkey** (under **System**) onto a key.
2. Click the arrow next to its **Hotkey** box and pick a key your keyboard doesn't have, from **F13**
   to **F24**. Use a different one for each Stream Deck key.
3. In Stream Studio's **Shortcuts** page, click the box next to what that key should do, then press
   the Stream Deck key.

For one key that goes live and stops, use **Hotkey Switch** instead, with the Go live key on one side
and the Stop streaming key on the other. Rather use normal keys? Set something like Ctrl+Alt+1 in
Stream Studio first, then press the same keys in the Stream Deck's Hotkey box.

A Stream Deck key for a sound follows the same rule as the sound's key on your keyboard: it plays while
you're live, or while you test your keys. For a sound, a key from **F13** to **F24** is fine: your
keyboard doesn't have those, so the sound editor's warning that your game won't get the key doesn't
matter there.

The Stream Deck's own **OBS Studio** buttons only work with your own OBS. With the built-in video
engine, use Hotkey buttons like these.

## The video engine

Stream Studio has OBS's video engine built in: libobs from OBS Studio 32.2.2, the same engine OBS
itself runs on. It runs invisibly in the background, the way some apps have a web browser built in:
there's no OBS window, tray icon or popup, and OBS doesn't need to be installed or open. It makes your
picture and sound from your scenes, shows the live picture in Studio and sends your stream to Stream
Studio on this PC, which passes it on to each platform.

It's downloaded with the other tools (OBS's official 32.2.2 release from GitHub, about 180 MB, checked
against a fixed fingerprint before it's used). Only the engine's parts are unpacked, about 330 MB, into
`%LOCALAPPDATA%\StreamStudioData\tools`, where they stay when Stream Studio updates. It never uses or
changes an OBS you've installed yourself.

**Settings → Video engine** chooses how Stream Studio makes your picture:

- **Built-in (recommended):** Stream Studio makes your picture and sound itself, with OBS's engine
  built in. New installs start with this.
- **My own OBS (advanced):** Stream Studio controls OBS Studio on this PC in the background. Choose this
  if you rely on OBS plugins. See [My own OBS (advanced)](#my-own-obs-advanced).

With the built-in engine, the card shows how the engine is doing (with **Try again** if it isn't
working) and when your scenes were copied, with these buttons:

- **Copy my scenes from OBS** (or **Copy my scenes from OBS again**): see
  [Copy your scenes from OBS](#copy-your-scenes-from-obs).
- **Bring my changes over from OBS**: see [Bring my changes over from OBS](#bring-my-changes-over-from-obs).
- **Copy from Streamlabs** (when Streamlabs is on this PC): see [Copy from Streamlabs](#copy-from-streamlabs).
- **See what was copied**.

If OBS is still open, the card reminds you to close it before you go live, so your camera is free for
Stream Studio. You can't change the video engine while you're live.

A few things only work with the built-in engine, like [Makeup and touch-up](#makeup-and-touch-up). With
your own OBS, Stream Studio says so where you would add them.

### Switch from your own OBS

If you set up Stream Studio before it had a built-in engine, Go Live shows **New: stream without OBS**
(not while you're live). **Set it up** opens a page that lists exactly what will happen:

1. Download Stream Studio's video engine, if it isn't downloaded yet.
2. Copy your scenes, sound and picture quality from OBS. Your OBS stays exactly as it is.
3. Switch Stream Studio to its video engine and start it with your scenes.

Press **Copy my scenes and switch**, or **Start fresh instead** to start with a simple scene and add
your camera, screen and sound in Studio. You can switch back to your own OBS any time in Settings.

### Copy your scenes from OBS

Stream Studio can copy the scenes you use in OBS (your current scene collection), with your mic and
desktop audio devices and your picture size, frames a second and bitrate. It only reads OBS's files and
never changes anything in OBS. Then it shows **Your scenes are in Stream Studio**, with anything worth
knowing in three groups:

- **Needs you:** things to do in Studio before you go live. For example, **Camera not found: pick your
  camera** when a camera isn't plugged in, a picture or video file that's no longer on this PC (pick it
  again in Studio), a file or web page on another computer's network share (left empty for safety: pick it
  again if you trust it), or Stream Studio's overlay if it wasn't in your OBS scenes (Studio can add it).
- **Changed so it works here:** what Stream Studio adjusted for you. For example, scenes change with a
  fade instead of another transition, your NVIDIA graphics card (or the processor) makes the video,
  video is H.264, sound is stereo, a capture card's buffering is turned off so its picture and sound
  stay in sync, a game capture that used a hotkey captures any full-screen game instead, and a mic that
  used push-to-talk is always on (mute it with its button or a shortcut instead).
- **Didn't come across:** things that stay in OBS, such as sources or filters from OBS plugins, the
  Automatic Scene Switcher, the Output Timer, captions and your OBS hotkeys (set the ones you need on
  [Shortcuts](#shortcuts-and-stream-deck)).

Games, capture cards, cameras, web pages, effects and sound filters all come across as they are.

Your OBS is unchanged. Changed something in OBS since? [Bring my changes over from
OBS](#bring-my-changes-over-from-obs) brings over just what you pick and keeps everything you made in
Stream Studio. **Copy my scenes from OBS again** in Settings → **Video engine** starts over instead: it
replaces all the scenes in Stream Studio (a backup copy is kept). Close OBS before you go live, so your
camera is free for Stream Studio.

### Bring my changes over from OBS

Made a new scene in OBS, or changed one? **Bring my changes over from OBS** (next to **New scene** in
Studio, and in Settings → **Video engine**) brings just those changes over. It only reads your OBS
files: nothing in OBS changes.

1. Pick the **Scene collection**. The one OBS uses now is **suggested**.
2. Stream Studio lists what's new or changed in OBS, for example a new "Gaming" scene with your game,
   capture card and webcam. Ticked things come over; untick anything you don't want.
3. Where you and OBS both changed something, Stream Studio keeps yours unless you pick something else:
   - A scene you changed in Stream Studio that OBS changed too: **Keep mine**, **Use the OBS version**
     or **Keep both**.
   - A scene that may have been renamed in OBS: **Rename mine**, **Keep both** or **Keep mine**.
   - A scene that isn't in OBS any more: **Keep it** or **Remove it**. Nothing is removed unless you
     pick **Remove it**.
4. Click **Bring over**.

Before it changes anything, Stream Studio saves a copy of your scenes. **Undo last bring-over** (on the
same page) puts them back exactly as they were.

### Copy from Streamlabs

**Copy from Streamlabs** (next to **New scene** in Studio, in Settings → **Video engine** and in the
Welcome steps) copies your Streamlabs scenes, widgets and sound. It only reads Streamlabs' files:
nothing in Streamlabs changes.

1. Pick the **Scene collection**. The one Streamlabs uses now is **suggested**.
2. Untick any scene you don't want, then click **Bring over**. If a scene has the same name as one you
   made in Stream Studio, you choose: **Keep mine**, **Use the Streamlabs version** or **Keep both**.

What comes across:

- **Widgets** (alert box, chat box, emote wall, media share, poll, goals, viewer count, event list, tip
  jar and the rest) and other web pages, with their size, custom CSS, whether they refresh when their
  scene comes on, and their sound. Their addresses contain your private Streamlabs link, so Stream
  Studio shows a name like "Streamlabs alert box" instead, keeps the address locked to your Windows
  account and never writes it to its logs.
- **Pictures**, **videos**, **text** and colour blocks.
- **Screen capture**, as a whole screen, a window or a game (whichever it was set to capture).
- **Cameras and capture cards**, with their sound settings.
- **Mic and desktop audio**, with their volume, mute, **Hear it in my headphones** setting and sound
  effects, and video effects like green screen, crop and scale.
- Where everything is: position, size, crop, rotation, hidden or shown, and locked. Your Streamlabs
  canvas (for example 2560x1440) is resized to Stream Studio's picture. Folders are flattened, keeping
  everything in the same order.
- **Your vertical (phone) layout** from Streamlabs' dual output, as each scene's TikTok picture (see
  [Arrange TikTok's picture](#arrange-tiktoks-picture)). Things that showed only on the phone layout
  stay hidden on TikTok too, as they are on Twitch. Nothing changes on Twitch.
- **Your chat box** shows on Twitch as before. On TikTok it's hidden in every scene, with or without a
  phone layout, because TikTok's rules for going live don't allow chat from other sites (see
  [Chat on TikTok](#chat-on-tiktok)).

What doesn't: transitions (scenes change with a fade), hotkeys and guest camera settings. Streamlabs
text that's updated by Streamlabs (like a "latest follower" label) only changes while Streamlabs is
running. After copying, Stream Studio lists anything that didn't come across, in plain words.

**Run it again any time.** The next time, Stream Studio shows only what's new or different in
Streamlabs, and you pick what comes over. For a scene you've already copied, it offers
**TikTok layout for "…"**, ticked: it brings your phone layout over as that scene's TikTok picture
without copying the scene or anything in it again, and your Twitch layout stays as it is. Pick
**Skip** to leave that scene's TikTok picture as it is. When nothing is new, it says **Everything from
Streamlabs is already here.**

Before it copies anything, Stream Studio saves a copy of your scenes, and **Undo last bring-over** puts
them back.

### If the video engine stops

The video engine runs in its own process, so if it ever stops unexpectedly Stream Studio stays open,
says **The video engine stopped. Starting it again…** and starts it again with your scenes. If you were
live, it goes live again by itself and tells you; viewers may see a short pause. If it can't start
again, it says so and shows **Try again**. Details go in the engine's log in
`%LOCALAPPDATA%\StreamStudioData\logs` (see [Troubleshooting](#troubleshooting)).

### Where your scenes are saved

With the built-in engine, your scenes are saved in `%APPDATA%\StreamStudio\engine\scenes.json` (OBS's
own format) a couple of seconds after each change and when Stream Studio closes. A copy goes into
`engine\backups` every 10 minutes while you make changes (the newest 20 are kept), plus one before
each copy from OBS. If the scenes file can't be read, Stream Studio opens the newest backup that works
and tells you; the unreadable file is kept next to it.

### Switch back to your own OBS

In Settings → **Video engine**, choose **My own OBS (advanced)**. Stream Studio asks first, closes its
video engine and connects to OBS on this PC instead, so OBS needs to be open. Your scenes in Stream
Studio are kept, so you can switch back any time.

## My own OBS (advanced)

If you'd rather keep using OBS, choose **My own OBS (advanced)** in Settings → **Video engine**. OBS
then captures your camera, screen and sound and turns them into video, and Stream Studio controls it
through obs-websocket, which is built into OBS 28 and newer, so OBS can stay in the background. The
**OBS** page (under **Setup** in the sidebar, only shown in this mode) is where you connect them.

### Connect Stream Studio to OBS

1. In OBS, open **Tools → WebSocket Server Settings**, tick **Enable WebSocket server**, then click
   **Show Connect Info** and copy the password.
2. In Stream Studio, open **OBS setup**, paste the password and click **Connect**.
3. Click **Set up OBS for me**. Stream Studio:
   - backs up your current OBS stream settings (use **Restore my old OBS settings** to undo; not for OBS
     on another PC, see [OBS on another PC](#obs-on-another-pc)),
   - points OBS at Stream Studio (Service: Custom, Server: `rtmp://127.0.0.1:1935`, plus your private
     Stream Studio key),
   - adds the **Stream Studio Overlay** browser source to your scene, with **Control audio via OBS**
     turned on so soundboard sounds go out on stream,
   - keeps the video bitrate at 6000 kbps or less and sets audio to 160 kbps when OBS is in Simple output
     mode. Simple mode can't send a keyframe every 2 seconds; [Stream quality](#stream-quality) can.

If you'd rather do it by hand, the OBS setup page shows each value with a **Copy** button: in OBS go to
Settings → Stream → Service: **Custom…**, and paste the Server and Stream Key. Then add a **Browser**
source with the overlay URL, width 1920, height 1080, and tick **Control audio via OBS**.

**Recommended OBS output settings:** Rate Control **CBR**, Bitrate **6000 Kbps or less**, Keyframe
Interval **2 s**, and a 1920×1080 canvas. Stream Studio forwards the same encoded stream to every
landscape platform, so it has to suit Twitch, which has the strictest limits.
[Stream quality](#stream-quality) sets all of this for you.

### OBS in the background

The **OBS in the background** card on the OBS page shows whether OBS is open, with **Start OBS**,
**Show OBS** and **Restart OBS** buttons.

- **Open OBS automatically, minimized to the tray, when Stream Studio starts** is on by default. OBS's
  icon sits in the tray next to the clock, and Stream Studio connects to it by itself.
- Stream Studio looks for OBS where its installer puts it (the `OBS Studio` registry entry, then
  `C:\Program Files\obs-studio`). If yours is somewhere else, click **Find OBS…** and choose its
  folder.
- **Show OBS** (or **Open OBS** on Studio) brings OBS's window to the front, for anything Stream Studio
  can't change yet.
- Stream Studio never forces OBS to close. **Restart OBS** asks first, then closes OBS the normal way.
  OBS can't close while it's showing a message or a window that waits for an answer (like the sign-in
  popup or OBS's Settings), so Stream Studio says so straight away and brings that window to the front:
  click **OK** or close it, then try again. If OBS still doesn't close, Stream Studio brings it to the
  front and changes nothing. OBS is never closed or restarted while it's streaming or recording.
- **Close OBS when I quit Stream Studio (only the OBS that Stream Studio opened)**, in Settings →
  **App**, is on by default. When you quit, Stream Studio closes the OBS it opened itself (when it
  started, or with **Start OBS**, **Restart OBS**, a fix or a stream quality change), the normal way.
  It never closes an OBS you opened yourself, another streaming app like Streamlabs, or OBS on another
  PC. If OBS is streaming, recording or waiting for an answer, Stream Studio leaves it open and tells
  you why.

If OBS runs on another PC, Stream Studio can't start, close or change it from here, but Studio works
the same way.

### OBS on another PC

Stream Studio can control OBS on another PC on your home network (type that PC's name or address on the
**OBS** page instead of `127.0.0.1`). OBS's picture then has to cross your network to reach Stream
Studio:

1. In Stream Studio's Settings, turn on **Allow OBS on another PC**. Only this PC and your other PC can
   then send to Stream Studio, and nobody can push a picture off while it's arriving. Stream Studio lets
   in the PC it controls OBS on by itself. To let in a different PC, type its name or address in **Your
   other PC's name or address** (its name is in Windows Settings → System → About, **Device name**, on
   that PC; an address must look like 192.168.1.20). Settings says **Only your other PC and this PC can
   send to Stream Studio.** once it has found it. It looks again every 30 seconds, so it follows a PC
   that gets a new address on your network (if you typed your other PC's address rather than its name,
   type the new one). If Windows asks, allow Stream Studio through the firewall.
2. On the OBS page, click **Set up OBS for me**. It points that OBS at this PC's address on your network.
   Or do it by hand: Settings shows **Server for OBS on your other PC** with a **Copy** button, and the
   OBS page shows the Stream Key.

Your picture, and the stream key OBS uses for Stream Studio (not your platforms' keys), cross your home
network without a secure connection. So do the web addresses in your browser sources, like Streamlabs
widget links, because Stream Studio reads and changes them in OBS on that PC. Use this only on a home
network you trust.

Stream Studio never reads OBS's stream settings from another PC, because they include your stream key
and would cross your network. So it doesn't back them up there, and **Restore my old OBS settings**
isn't shown: to go back, open Settings → Stream in OBS on that PC and choose your service again. The
OBS page's **OBS sends to Stream Studio** row says **Check on that PC**, and Go Live's checklist
reminds you to check it there. [Stream quality](#stream-quality) is shown but can only be changed in
OBS on that PC.

### Fix the OBS sign-in popup

If OBS says **"Authentication Failure: Failed to authenticate Twitch: Failed to get token from remote:
The requested URL returned error: 400"** every time it starts, it's still holding an old Twitch
sign-in. It doesn't affect your stream: OBS sends your picture to Stream Studio, and Stream Studio
sends it to Twitch with your stream key.

When Stream Studio finds an old sign-in, the OBS page shows **Fix the OBS sign-in popup**, and Studio
shows a one-line note with the same button (**Tell me more** shows the details; **Not now** hides the
note until Stream Studio starts again). If the popup is on screen, click **OK** on it first. Then click
**Close OBS and fix it** (or **Fix it** if OBS is closed). Stream Studio:

1. backs up OBS's settings to `%APPDATA%\StreamStudio\obs-backups` (with a `README.txt` that says how
   to put them back),
2. closes OBS the normal way (OBS writes the sign-in back when it closes, so it has to be closed
   first),
3. removes the old sign-in and opens OBS again in the background.

It won't do this while you're live. To do it in OBS instead: Settings → Stream → Service: **Twitch** →
**Disconnect Account**. Then click **Set up OBS for me** in Stream Studio again, so OBS sends to
Stream Studio.

### Changes you make in OBS

You can still change things in OBS, and Stream Studio follows along: new, renamed and deleted scenes
and sources, the scene viewers see, Studio Mode, showing, hiding, locking, moving and reordering,
volume, mute, monitoring and mic filters. Switching OBS to another scene collection or profile reloads
everything. If OBS closes or restarts, Stream Studio reconnects by itself.

### Older OBS versions

Studio needs OBS 28 or newer. Stream Studio checks what your OBS can do when it connects and works
around anything missing. On OBS 28, 29 and 30.0, OBS doesn't tell Stream Studio when you change a
source's settings in OBS itself. So if you fix a camera there, the **Camera not found** note can stay
until you next open Studio. OBS 30.1 and newer tell Stream Studio straight away.

## Stream tools

Every tool draws on a transparent 1920×1080 page, the **Stream Studio overlay**, that your scenes show
as a web page source. Changes appear on stream instantly, and the preview inside Stream Studio shows
exactly what the overlay shows.

- **Soundboard:** make as many boards as you like and drag in MP3, WAV or OGG files (up to 20 MB each),
  click **Record** to make a sound yourself (see [Record a sound](#record-a-sound)), or click **My
  recordings** to use one you've recorded or brought in before (see [My recordings](#my-recordings)).
  Give each sound a name, emoji, volume and a key that works while you're live (see
  [Sound keys](#sound-keys)). In **✏️ Edit**, add tags such as **Funny** or **Raid** and put each
  tag in a tag group. Tag groups are shared by every board, so a group you make once is available
  everywhere. The filter button on the board opens the groups; choose a tag, or choose its group to
  choose every tag inside, and the board shows only sounds with at least one chosen tag. Sound groups
  with no matching sound are hidden for the moment. Collapse a tag group to make the list easier to
  scan, or click **Clear** to put the whole board back exactly as it was. Each board keeps its own
  temporary filter while this page is open. The same tag filter is beside sound pickers on Alerts,
  Goals, Timers and Sound rewards.
  Use **+ New group** to name a sound group on a board, or **+ Subgroup**
  to make a group inside another, as far down as you like (for example, **Greetings** → **Tony
  Soprano** → **Sarcastic**). Group names must be different on the same board, even in different
  folders; capitals don't make them different. Drag a sound onto a group to move it, onto another
  sound to put it before it, or onto **Unassigned** to take it out. On the Soundboard page, the picked
  card lifts above the page and follows your pointer; a valid target lights up, and letting go outside
  one smoothly puts the card back. Drag a group header onto another
  header to put it before that group; use the end of a list to move it to the end. Open a group and
  drop another group inside it to nest it, or choose **Parent group** in **Edit group**. The same
  moves work in the pop-out. Click a group to show or hide it; unassigned sounds keep their own
  colour. **Edit group** changes its name or colour; deleting a group makes its sounds unassigned
  and keeps its subgroups in its parent. Dragging and group changes can be undone.
  To refine an existing sound, click **✏️ Edit** (or right-click it), then use **Trim sound**: move
  **Start** and **End**, press **Preview trim**, and press **Save trim**. **Use whole sound** restores
  the full file; Undo also puts back the previous trim. The original file is never overwritten. The
  **Volume** slider goes from 0% to 200%: 100% is the original level, and quiet sounds can be boosted;
  loud peaks are limited to prevent distortion. The master volume still applies to every sound. New
  recordings made from this page keep the full capture, including quiet parts cut when you first saved;
  older recordings can only be adjusted within the audio they already kept. A sound's name is also its
  file name; renaming it updates the cloud library copy when it has already been sent, or uses the new
  name the next time it is sent. If several sounds share the same media file, one cloud name is used
  for that shared media; the first sound remains the original while it is still on a board, so renaming
  an alias does not overwrite it. Reordering does not change that selection; the selected sound's
  current name is reconciled when a sync run is available. While a stream or recording is active,
  or while another sync is running, a rename may be deferred until the next send.
  Switch between **On stream** and **Only me** (plays in the app, not on
  stream), and use **Stop all sounds** at any time. **Pop out** puts your sound buttons in a small window
  over your game (see [Soundboard over your game](#soundboard-over-your-game)).
- **Stickers:** drag in PNG, JPG, GIF or WebP images (up to 25 MB) or transparent WebM videos (up to
  50 MB). Drag, resize, rotate and layer them on the stage, show and hide them with an animation, hide
  them automatically after a few seconds, group them into presets and give them hotkeys.
- **Sticker maker:** grab a moment from your stream or drop in a picture, drag to choose the part you
  want, optionally clear a plain background and pick a circle or rounded outline, then make a sticker
  (added hidden on Stickers) or save Twitch emote files: square 28, 56 and 112 pixel PNGs in
  `Pictures\Stream Studio emotes\<name>\`. Animated GIFs stay animated (emotes are trimmed to Twitch's 60 frames and 5 seconds).
- **Goals:** followers, subs, tips or anything else. Show them as a bar, a ring or text, update them with
  +/− or by typing a number, and celebrate with confetti and an optional sound when a goal is reached.
  Goals are updated by hand for now.
- **Timers:** countdowns, "countdown to" a time, stopwatches and a stream uptime clock, with an optional
  end message and sound. You can add time to a running countdown (subathon style).
- **Text & banners:** banners, a scrolling ticker, lower thirds and a bar of your social media accounts.
  Each one shows in every scene or only in the scenes you pick. See [Text & banners](#text--banners).
- **Screens:** Starting soon, Be right back and Ending screens with an optional countdown and music.
  They cover everything while they're showing.
- **Chat overlay:** shows your Twitch chat on stream, each message with the Twitch logo. It reads public
  chat without logging in, and it hides commands, bots and anyone you block. It stays off TikTok's
  picture. See [Chat](#chat).
- **Alerts:** a sound, and a popup on stream, for Twitch follows, subs, cheers, raids and more. See
  [Alerts](#alerts).

Deleted items can be restored with **Undo** for a few seconds. Global hotkeys work even when Stream
Studio is in the background or minimized to the system tray (sound keys while you're live or testing
them); the [Shortcuts](#shortcuts-and-stream-deck) page lists them all.

**Show what viewers see behind**, above the stage on Stickers, Goals, Timers, Text & banners, Chat
overlay and Screens, puts the live picture behind your overlay, so you can place things around your
camera and game. It's there while the video engine (or your own OBS) is running. Your overlay is part
of that picture too, so something you've just moved can show twice for a moment. Turn it off to go
back to the empty stage.

### Text & banners

Open **Text & banners** in the menu, under **Stream tools**. A text is a banner, a scrolling ticker, a lower
third or a social media bar. The buttons at the top of the page add one to start from: **Follow me**, **Be
right back**, **Now playing**, **Welcome ticker**, **Like and subscribe**, **Scene title** and **Social media
bar**. Change its words, font, colours, animation and shortcut on its card, or drag it on the stage.

**Choose the scenes it shows in.** A text shows in every scene until you pick scenes for it. Under **Scene**,
click one of your scenes to work on just that scene (the one on air has a dot): the stage and the cards show
what viewers see there, and what you add shows in that scene only. **All scenes** goes back to the full list.
On a text's card, the buttons after **Shows in** turn each scene on or off for it, and **Remove from this
scene** takes it out of the scene you're working on while it stays in the others. Texts that aren't in the
scene you picked are listed under **Not in “…”**, each with **Show in this scene**. So a **Like and
subscribe** ticker can run in your game scene and stay out of your **Starting soon** scene.

- A text's card says **Showing** while viewers can see it. One that's switched on but not in the scene viewers
  are in says **Waits for its scene**, and shows as soon as they reach one of its scenes. One that shows only at
  scene start says **Shown at scene start** once its seconds are over, until viewers switch to one of its scenes
  again, and a social media bar with no account to show says **Nothing to show**. **Hide** switches a text off
  in every scene, and its card says **Hidden**.
- A text that says **Every scene** also shows in scenes you make later. One with scenes picked doesn't, until
  you turn the new scene on for it.
- Renaming a scene keeps its texts, and a scene you duplicate starts with the same texts as the original.
  Deleting a scene doesn't delete its texts: one that only showed there says **No scene** until you pick a
  scene for it.
- When Stream Studio can't tell which scene is on (the video engine or your own OBS isn't running), only the
  texts that show in every scene appear on stream.

**Scene changes.** When viewers move to another scene, the texts that belong to it come in with their own
**Animation**, and the ones that don't go out with a short fade. A text that shows in both stays where it is.

- **Scene title** is a banner that says the name of the scene for 5 seconds each time viewers switch to it,
  then goes. Change the seconds on its card.
- **Only at scene start (seconds)** does the same for any text: it shows for that many seconds each time
  viewers switch to one of its scenes, with its animation, then hides. 0 keeps it up the whole time.
- Type **{scene}** in a text's words to show the name of the scene viewers are in, like **Now in {scene}**.

**Social media bar.** The **My social media** card on the same page keeps your accounts once, for every bar.
Pick a network, type your name there (or paste the address of your page) and click **Add account**, or click
**Add my Twitch** to add the channel you've [connected](#connect-twitch-once). **Show** switches an account off
without removing it. The networks are Twitch, YouTube, TikTok, Instagram, X, Facebook, Discord, Kick, Threads,
Bluesky, Reddit, Patreon, Ko-fi and Website. Stream Studio only shows the names and icons: it doesn't sign in
to these sites, so there's nothing to connect. Twitch shows its logo; the other networks show their name on a
label in their colour.

On a social media bar's card:

- **Layout** is **Scroll across**, which shows your accounts one after the other in a loop at the **Scroll
  speed** you choose, or **Stand still**, which shows them side by side. Standing still shrinks the words to fit
  the bar, so make the bar wider or pick fewer accounts if they get small.
- **Show names next to the icons** adds your name beside each icon. **Coloured icons** shows each network in its
  own colour; turn it off for all white.
- **Accounts in this bar** (once you have more than one) chooses which accounts this bar shows, so one bar can
  hold YouTube and TikTok and another just Twitch. A bar with nothing to show stays off stream. Removing an
  account takes it out of every bar, and **Undo** puts it back in the bars that had it. A bar that picks its own
  accounts keeps this list on its card even when only one account is left, so a bar left with nothing can show
  that one.

### Alerts

Open **Alerts** in the menu, under **Stream tools**, and turn on **Play alerts**. Each kind of alert has
its own card:

| Alert | When it plays | Its smallest amount counts |
|---|---|---|
| Follows | Someone follows your channel. | |
| New subs | Someone subscribes for the first time. | |
| Resubs | A subscriber shares their resub in chat. | Months |
| Gifted subs | Someone gifts subs (one alert for the whole gift, however many subs). | Gifted subs |
| Cheers | Someone cheers with bits. | Bits |
| Raids | Another streamer raids you. | Viewers |
| Channel point rewards | Someone redeems one of your rewards. Off until you turn it on. | |
| Hype train starts / ends | A hype train starts, or ends (with the level it reached). | |
| Charity donations | Someone donates to your Twitch charity campaign. Off until you turn it on. | Whole amount |

Follows and raids work for every Twitch channel. Twitch only has subs, Bits, channel points, hype trains and
charity for Affiliates and Partners, so those alerts can only play once your channel is one. **Send test
alert** always works.

On each card:

- **On** turns that kind on or off.
- **Sound** is one of your soundboard sounds, or drop in an MP3, WAV or OGG (up to 20 MB). Stream Studio
  doesn't come with alert sounds, so each kind is silent until you pick one: a card that's on says so while
  it has none, and **Send test alert** lets you hear what you picked. **Volume** is multiplied by the master
  volume on the Soundboard page. With no sound, only the popup shows.
  An alert keeps the sound you picked, even if you later delete or replace it on the Soundboard page.
- **Show a popup on stream** shows a card with your words and an optional picture, GIF or WebM. In the
  words, **{name}** becomes the viewer's name, and **{amount}**, **{months}**, **{level}**, **{tier}**,
  **{reward}** and **{charity}** what fits that kind (the card says which). "1 subs" reads as "1 sub".
  **Show their message under it** adds a cheer's, resub's or reward's own words. Viewers' names and words
  always show as plain text.
- **Seconds on stream** is how long the popup stays up, and how long the next alert waits. A sound that's
  longer than this is stopped when the time is up.
- **Send test alert** plays it next with made-up details (like **TestViewer cheered 100 bits!**): right after
  the alert on stream and the quiet seconds after it, ahead of any alerts waiting, even when alerts are off
  or paused.

**Playing now** shows the alert on stream and how many are waiting. **Skip this alert** takes it off and
stops its sound, **Pause alerts** keeps new ones waiting (tests still play), and **Clear waiting alerts**
drops the ones waiting. **Quiet seconds between alerts** is 1 unless you change it, and **Where popups
show** moves them. Popups start at the top of the middle strip, so they're on TikTok's picture too; put them
top left or top right to keep them off it. Alert sounds play where **On stream** or **Only me** says on the
Soundboard page, and **Stop all sounds** stops them. After 15 follow alerts in a minute (follow bots), the
rest are skipped, and at most 30 alerts wait.

**When it listens.** Alerts need [Twitch connected](#connect-twitch-once). Stream Studio listens to Twitch
only while alerts are on and you're live on Twitch (from Stream Studio, with Twitch turned on in Go Live),
or whenever it's open if you choose **Whenever Stream Studio is open** (useful if you go live from
somewhere else). Twitch doesn't replay what happened while Stream Studio wasn't listening.

**Approving them on Twitch.** Twitch only sends follows, subs, cheers, rewards, hype trains and charity
donations to apps you've approved for them. The Alerts page says what the alerts you turned on still need,
like **see your new followers**. Click **Connect Twitch again**: the Twitch page shows a code to approve,
like the first time, and your Twitch connection keeps working until you approve it. Approve it on the
Twitch account you connected; on another account Stream Studio keeps the one it had and says so (to
switch accounts, click **Disconnect Twitch** first). Turning on another kind later can ask once more.
Raids need no approval. If Twitch refuses a kind, the Alerts page says which and offers **Connect Twitch
again** (the Twitch page does too). After you approve, Stream Studio asks Twitch for that kind again, and
if Twitch still says no it stops asking until you connect again or your alerts or permissions change.

**Channel point sound rewards.** Under **Sound rewards**, turn on **Use sound rewards** and reconnect
Twitch to approve seeing and managing channel point rewards. Twitch requires an Affiliate or Partner
channel. Add a reward with a name, point cost, sound, volume and optional cooldown; you can edit, pause,
resume, test or delete rewards created here. Twitch allows up to 50 rewards per channel. Stream Studio
can manage only rewards created with the same Twitch app Client ID; existing rewards aren't imported.

These rewards play the entire sound without a popup and replace the general channel point alert for that
reward. They share the alert queue, master volume and **When it listens** setting above. Turn on **Play
alerts**, choose **On stream** on the Soundboard page, and connect an OBS stream overlay. With more than
one eligible overlay connected, Stream Studio sends each reward to the oldest connection only, so it
doesn't play twice. A test doesn't affect Twitch redemptions. The overlay's completion report marks a
redemption fulfilled; it doesn't prove that viewers heard the sound. Ending the stream cancels active and
waiting real rewards (manual tests still work), and playback failure, skipping or the four-hour timeout
leaves the redemption pending for review or refund on Twitch. Keep Twitch's request queue enabled for
these rewards; if changed to fulfill automatically, Twitch may fulfill even an unplayed sound.

On a graceful quit, Stream Studio tries to pause only its enabled, unpaused managed rewards and remembers exactly
which ones it changed. It resumes only those marked rewards when alert listening starts again; rewards
that were already disabled or paused stay that way. Twitch doesn't resend redemptions missed while the
app wasn't listening. If a creation is interrupted or local saving fails, a disabled reward may be left
on Twitch; check and remove it there before creating another. If a sound file goes missing, edit the
reward to choose a new sound before resuming it.

Pausing needs a working Twitch connection and is limited by the app's shutdown time budget. If Twitch is
unreachable, quitting is forced, or pausing takes too long, rewards may remain available; pause them on
Twitch when you cannot play them.

Deleting first pauses the reward and checks Twitch for pending redemptions; review or refund any pending
requests before deleting. Twitch says deleting a reward can mark its pending requests fulfilled, including
if requests arrive concurrently or the reward is deleted directly on Twitch.

Tips and donations through Streamlabs or StreamElements aren't Twitch events, so they aren't here. If you
use their alerts (for example a Streamlabs alert box copied into your scenes), turn those off, or your
viewers get every alert twice. **Recent alerts** keeps the latest 20 until you close Stream Studio, and
**Replay** plays one again, next in line like a test alert; viewers' names are never saved or written to
a log.

### Soundboard over your game

Play your sounds without leaving your game. The pop-out soundboard is a small window that stays on top
of your game, with the sound buttons from the **Soundboard** page.

**Open it** with **Pop out** at the top of the **Soundboard** page, or right-click the Stream Studio icon
next to the clock and choose **Pop out soundboard**. The first time, it's on the left side of your main
screen. To close it, click **×** in its top corner, **Close pop-out** on the **Soundboard** page, or
**Close soundboard window** on the Stream Studio icon's menu.

- Each sound is a button with its emoji, name, colour and key (**Not set** when it has none). Click it to
  play the sound, exactly like on the **Soundboard** page: on stream or only in your headphones, as
  **On stream** or **Only me** says. The button lights up for a moment. Right-click a sound, or focus it
  and press the **Menu** key or **Shift+F10**, to open its editor in Stream Studio and adjust its trim, volume
  or tags. A sound also shows up to two tag names on its button.
- The filter button above the board opens the same tag groups and tags as the main Soundboard page.
  Choose one or more tags to show matching sounds; choosing a tag group chooses every tag in it.
  Matching groups open automatically and groups with no matching sound are hidden. A filter is kept
  separately for each board until the pop-out closes, and **Clear** restores the board's previous layout.
- Drag a sound onto another group to move it, onto another sound to put it before that sound, or onto
  **Unassigned** to take it out of a group. Drag a group header onto another to reorder it, or open
  a group and drop a group inside it to nest it. The change appears on the **Soundboard** page too
  and can be undone.
- **+ New group** names a new group. The **+** beside a group names a subgroup inside it. Group
  names must be different on the same board, regardless of capitals or where they're nested.
- Click **Record sound** to open **Record a sound**. After recording, choose **Group** before saving to
  add the sound directly to a group. **New group**, at the bottom of the list, opens a naming dialog;
  it won't create a group with a name already on this board. The new group is selected for the sound.
  You can click **Record sound** again to bring the recorder to the front. The full capture is kept so
  you can later trim it again from **Edit**.
- **Record video** starts local video recording; while it runs, the button shows **Stop** and its clock,
  and you can stop it there. The clock and status also follow a recording started on the separate
  **Record** page or with a shortcut. This is independent of the sound recorder.
- **Stop all** stops every sound that's playing.
- With more than one board, a button for each board shows along the top. Click one to switch boards.
- The line at the bottom says whether your sound keys work right now, with **Test keys** next to it (see
  [Sound keys](#sound-keys)).
- Drag any empty spot to move it, even to your other screen, and drag an edge or corner to resize it.

**It never takes the keyboard from your game**: not when it opens or closes, when you click a sound, or
when you move or resize it. Click a sound in the middle of a fight and keep moving with your keyboard.
It isn't on the taskbar or in Alt+Tab.

- It only opens when you open it. It remembers where you put it, its size and the board it shows. If it
  was open when you quit Stream Studio, it opens in the same place next time; if you closed it, it stays
  closed. If its screen isn't there any more, it goes back to your main screen, so it never opens where
  you can't see it.
- Its dark background keeps the buttons easy to read over a bright game. Your clicks on it never go
  through to your game.
- Closing Stream Studio closes it too. While you play, minimize Stream Studio instead of closing it (or
  set Settings → **App** → **When I close the window** to **Keep it running in the tray**).

**Your game.** Like the [chat window](#chat-window-over-your-game), it shows over games set to
**Fullscreen (Windowed)** or **Windowed**. A game in exclusive full screen can cover it.

**Viewers don't see it.** Game capture and window capture, which your scenes use to show your game, only
show that game or window, never windows on top of it. Stream Studio also asks Windows to leave the
pop-out soundboard out of captures of your whole screen (display capture) and out of screenshots.

To scroll a board with lots of sounds with the mouse wheel, **Scroll inactive windows when I hover over
them** must be on in Windows Settings → Bluetooth & devices → Mouse. It's on unless you turned it off.

### Sound keys

Each sound can have its own key, so you can play it from your game without clicking anything. On the
**Soundboard** page, click **✏️ Edit** on a sound, click the box next to **Sound shortcut**, and press
the keys.

**When they work.** Your sound keys work:

- while you're live;
- for a minute after your stream stops, in case it's only reconnecting;
- while you test them.

The rest of the time, Stream Studio lets go of those keys, so your game and other apps get them. Your
other shortcuts, like Mute mic, Stop all sounds and the chat window's Ctrl+Alt+C, work all the time.

**Test them.** Click **Test keys** on the **Soundboard** page or in the pop-out soundboard. Your sound
keys work for 10 minutes, and the time left shows. Click **Stop test** to end it sooner. A key plays its
sound where **On stream** or **Only me** says, and viewers can't hear it, because you aren't live. A test
never starts by itself and isn't remembered: it ends when you close Stream Studio. Going live ends it
too, because your keys are on anyway. **Test keys** shows while you aren't live and at least one sound
has a key.

**Good keys.** While your sound keys are on, only Stream Studio gets those keys, and your game doesn't.
So pick keys your game doesn't use:

- **Ctrl+Alt and a number**, like Ctrl+Alt+1, Ctrl+Alt+2 and so on, makes a good sound key. Games rarely
  use those. When a sound has no key yet, the sound editor suggests it.
- **Ctrl+Alt+C** is the chat window's, and each key can only do one thing: if a sound's key is the same
  as another shortcut's, the sound editor or the **Shortcuts** page says so, even while your sound keys
  are off.
- A key without Ctrl, Alt, Shift or Win (a number-pad key, or **F13** to **F24** from a Stream Deck)
  works too, but the sound editor warns you: "While your sound keys are on, your game won't get this
  key."

Under the key, the sound editor says "Works while you're live, or while you test your keys." That's not
a problem: it's when the key works. The **Shortcuts** page lists sound keys under **Other shortcuts**,
with the same words while they're off. The **Soundboard** page and the pop-out soundboard say whether
they're on right now.

If a sound key can't be used when your keys switch on (usually because another app already uses it), a
Windows notification tells you once, so you know even while you're in your game. Pick another key for
that sound with **✏️ Edit**.

[Stream Deck](#use-them-from-a-stream-deck) keys for sounds follow the same rule.

### Record a sound

Make a sound without another program. Wherever Stream Studio asks for a sound, there's a **Record** button
next to **Browse**, and a **My recordings** button next to that (see [My recordings](#my-recordings)):

| Page | Where the Record button is |
|---|---|
| Soundboard | **Add sounds**, and **Replace file** when you edit a sound |
| Alerts | each alert's sound |
| Goals | a goal's sound |
| Timers | a timer's sound |
| Screens | a screen's music |

**Record** opens a small window, **Record a sound**, that stays on top. Drag it by its title to move it.

1. **Choose what to record.** **Microphone (input)** is what you say. **Speakers or headphones (output)** is
   everything your PC plays, like a video, a game or a song. Both are on to start with, and they're mixed into
   one sound. Untick one to leave it out, or pick another device from its list: **Default** is the one Windows
   uses now. A bar under each one moves when that device hears something, so you can check it before you
   start. Stream Studio remembers your choices for next time.
2. **Press Record**, make your sound, then press **Stop**. The clock shows how long you've gone, out of 1
   minute: at 1 minute it stops by itself.
3. **Check it.** Stream Studio cuts the quiet at the start and the end, and tells you when it did. Drag
   **Start** and **End** to keep more or less, and press **Play** to hear what you'd keep. The line beside
   **Play** says how long that is.
4. **Name it and press Save sound** (or press **Enter** in the name box). On the Soundboard, choose
   **Group** to add it there straight away. **New group** at the bottom opens a naming dialog; group
   names must be unique on that board. The sound is added where you clicked **Record**, the same as a
   file from **Browse**, and a copy is kept in
   [My recordings](#my-recordings) so you can use it again anywhere.

**Record again** starts over. **Discard**, **Esc** and the **×** close the window without saving: if you've
recorded a second or more, Stream Studio asks **Throw this recording away?** first. When a device or group
list is open, **Esc** closes the list instead. Tab moves between the buttons.

**Good to know**

- **Use headphones.** With speakers, your microphone hears them too, and the recording echoes. Use
  headphones, or untick one of the two.
- **It listens while it's open.** From when the window opens until you close it, Stream Studio listens to the
  devices that are ticked, so the bars can move. Nothing is kept until you press **Record**, and Windows may
  show its microphone icon while the window is open. Closing the window lets go of the devices.
- **Nothing is saved until you press Save sound.** Going to another page in Stream Studio, or closing or
  quitting it, closes the recorder, and a recording you haven't saved is gone.
- **Viewers don't see it.** Game capture and window capture only show that game or window, never windows on
  top of it. Stream Studio also asks Windows to leave the recorder out of captures of your whole screen
  (display capture) and out of screenshots, like the [pop-out soundboard](#soundboard-over-your-game).
- **Your game keeps the keyboard** while you click the recorder to start or stop: a game that pauses when it
  loses the keyboard keeps running. While you check and name a recording, it's an ordinary window.
- **A sound from your speakers can lose its first moment.** Sound that starts in the first fraction of a
  second after you press **Record** can be missed. Press **Record**, then start the sound.
- **Two sounds, one recording.** If the microphone and the speakers together would be too loud, the whole
  recording is turned down a little so it can't crackle. A quiet one is never turned up.
- **Only one recorder at a time.** **Record** while it's open brings the open one to the front.
- **If a device doesn't work**, its row says why, with **Try again**, and for the microphone **Open Windows
  settings** when Windows is blocking it. See [Troubleshooting](#troubleshooting).

### My recordings

Every sound you save in the recorder is kept in **My recordings**: one list for the whole of Stream Studio, so
a sound you recorded for one page can be used on any other. Wherever there's a **Record** button, the **My
recordings** button beside it says how many you have, like **My recordings (3)**.

1. **Press My recordings.** A list opens with your newest recording first. Each one shows its name, how long it
   is, how much room it takes and when you made it, and the top of the list shows the total.
2. **Press Use** beside the one you want. It's added where you clicked, the same as a file from **Browse**: as a
   new button on the Soundboard, as an alert's sound, and so on, named after the recording. Where a place takes
   several sounds (**Add sounds** on the Soundboard), tick the ones you want and press **Use 3 recordings**.

**Close** or **Esc** closes the list and puts you back on the **My recordings** button. Tab moves between the
buttons. Each recording also has:

| Button | What it does |
|---|---|
| **Play** / **Stop** | Plays the recording so you can hear it before you use it. While it plays, the recording says **Playing** and its button says **Stop**. |
| **Rename** | Changes its name. Press **Save** (or **Enter**), or **Cancel** to leave it as it was. **Esc** closes the whole list, not just the rename. |
| **Delete** | Asks **Delete this recording? Sounds you've already added keep working.** **Delete** removes it from My recordings, and **Keep it** doesn't. **Undo** (or **Ctrl+Z**) brings it back, even after the note has closed. |

**Import from soundboard**, at the top, copies the sounds that are on your soundboards into My recordings, under
the names they have there, and says what it did, like **Added 5 sounds from your soundboard. 2 were already in
My recordings.** Press it whenever you like:

- A sound that's already in My recordings isn't added again, whatever it's called.
- A sound that can't be read, because its file is missing or damaged, is skipped, and the message says how many.
- Your soundboard isn't changed: nothing on it is moved, renamed or deleted, and every sound keeps working.
- It only brings in the soundboard. Sounds you added to Alerts, Goals, Timers or Screens, including ones you
  recorded with 0.13.0, aren't brought in.
- Nothing is brought in until you press it.

**Good to know**

- **Using a recording adds a copy.** The sound you add is its own copy, so deleting a recording from My
  recordings never takes away a sound you've already added, and deleting that sound never takes away the
  recording.
- **Play uses your PC's sound.** It plays on the speakers or headphones Windows uses now, the way the recorder's
  **Play** does, so if your stream shares **Desktop audio**, viewers hear it too. It stops when you close My
  recordings, leave the page, play another recording or quit Stream Studio. Only WAV sounds can be played here:
  an MP3 or OGG sound from your soundboard says **No preview**, and **Use** still works for it.
- **Nothing is deleted for you.** A minute of recording takes about 11 MB, and the top of the list shows the
  total, so you can delete what you don't need when your drive is getting full. My recordings holds up to 2,000.
- **A full drive doesn't lose your sound.** If a new recording can't be kept in My recordings, it's still added
  where you clicked **Record**, and a message says it wasn't kept.
- **Names are for you.** A recording's file is named by a code, not by its name, so renaming it only changes
  what you see. Names are made safe to use as a file name: at most 60 characters, and a blank one becomes
  **My recording**.
- **If the list is damaged**, Stream Studio keeps the damaged file, finds the sounds in the folder again and
  lists them as **Recovered sound**, so no sound is lost, only its name. Rename them to tell them apart.
- **Where they are.** `%APPDATA%\StreamStudio\recordings` (see [Your data and privacy](#your-data-and-privacy)).

## How Stream Studio keeps your keys safe

Anyone with your stream key can stream to your channel, so Stream Studio guards it all the way.

- **On your PC.** Your keys are encrypted so only your Windows account can read them, hidden on screen,
  and masked in every log, error message and **Copy diagnostics** report.
- **On the way to Twitch, YouTube and Kick.** Your stream goes over a secure connection, so people on
  the same network (your Wi-Fi, or a hotel's or café's) can't see your key. Before anything is sent,
  Stream Studio checks that it's really talking to the platform, the same way Windows checks a website,
  so a fake server can't pretend to be Twitch. If that check fails, nothing is sent, not even your key,
  and Go Live says what to try (see [Troubleshooting](#troubleshooting)). Stream Studio never switches to
  a connection that isn't secure by itself.
- **Servers that aren't secure.** If the server for Twitch, YouTube, Kick or a custom platform doesn't use
  a secure connection (a custom server on your own PC or home network is left alone), its card on Go Live
  says "This server isn't secure. People on the same network could see
  your stream key." For Twitch and YouTube, **Use the secure server** fixes it in one click. Servers
  with a secure connection show **🔒 Secure connection**, but only once your stream really uses it: if
  you switch while you're live, the card says your stream still uses the old server until you click
  **Apply now**.
- **TikTok.** TikTok doesn't offer a secure connection for streaming from apps, so Stream Studio sends
  to TikTok the same way other streaming apps do. TikTok gives you a new key every time you go live.
- **Inside your PC.** The video engine sends your picture to Stream Studio inside your PC only, with a
  private key, and nothing else on your network can reach it.
- **OBS on another PC (My own OBS).** With **Allow OBS on another PC** on, only that PC and this one can
  send to Stream Studio, and nobody can push your picture off while it's arriving. Your picture, and the
  web addresses in your browser sources (like Streamlabs widget links), still cross your home network
  without a secure connection, so use it only on a home network you trust. Stream Studio never reads
  OBS's stream settings from another PC, because they include your stream key. See
  [OBS on another PC](#obs-on-another-pc).
- **Your Twitch sign-in** (once you [connect Twitch](#connect-twitch-once)) is kept like your stream keys:
  encrypted so only your Windows account can read it, never shown, and masked in every log and **Copy
  diagnostics** report. It only goes to Twitch, over a secure connection, never to the overlay or your
  scenes. **Disconnect Twitch** deletes it from your PC and takes it back on Twitch.
- **If you think someone saw your key**, make a new one on the platform's website (on Twitch: Creator
  Dashboard → Settings → Stream → Primary Stream key → **Reset**) and paste it into Go Live. The old key
  stops working straight away.

## Use a BrandForge kit

In **Settings → App → Brand kit**, choose **Import and apply** and select a BrandForge **v1 kit JSON** export.
Stream Studio checks the version and fields before using it. It imports the palette, resolved light and dark roles,
heading and body font stacks, spacing, radius and shadow. The Stream Studio window and current text banners, timers,
goals, screens and chat use that look, and News adds the active kit as a theme.

Importing a kit does not upload or contact anything. The kit's name and normalized design tokens stay in
`studio.json`; an uploaded logo and the rest of the BrandForge icon data are not kept. The font stacks use fonts
installed on this PC, with the same system fallbacks as the BrandForge export. Use **Apply to graphics again** after
adding new stream graphics. **Remove** stops using the kit in the app; current stream graphics keep their colours
until you change or restyle them. Recent changes can undo the import or restyle.

## Your data and privacy

You don't need a Stream Studio account, and there are no ads, tracking or analytics. The installed app checks
GitHub's public release feed when it opens and once a day when it isn't live, downloads a newer stable package
and waits for you to restart before installing it. Turn that off in **Settings → App**; portable and development
copies don't check for updates. Saved files stay local by default. If you configure a cloud library and choose
to send media, those files go to your library. See the [privacy notice](PRIVACY.md) for what each service receives.

| Folder | What's in it |
|---|---|
| `%APPDATA%\StreamStudio` | `settings.json`, `studio.json` (your on-stream tools and any imported BrandForge kit's name and normalized palette/type tokens), `shallot.json` (the private [News](#news-produce-a-news-broadcast) scripts, script sections, rundown types, named editions and rundowns, teleprompter choice, transition choice, theme, network name and slogan, and links to recorded takes; the scripts and take links are never sent to the browser overlay), `media\` (your sounds and images), `recordings\` ([My recordings](#my-recordings): the sounds you recorded or brought in from your soundboard, and `library.json`, the list of their names), `face-looks.json` (the [makeup looks](#makeup-and-touch-up) you saved under **My looks**), `cloud-account.json` (the public connection details for your [cloud library](#keep-a-private-copy-in-your-own-cloud-library)), `cloud-library.json` (which files were sent and which were kept here), `engine\` (the built-in video engine's scenes in `scenes.json`, its settings in `engine-settings.json`, the scene backups in `backups\`, including the copies saved before each bring-over or copy from Streamlabs, and `import-ledger.json`, which remembers what came from OBS or Streamlabs so Stream Studio can tell what changed there), `obs-pictures\` (copies of pictures you put into scenes, so deleting a sticker never breaks a scene), `obs-backups\` (copies of your own OBS's settings made before Stream Studio changed them, and the stream quality restore point), `settings-backups\` (this PC's settings as they were before settings were [brought from another PC](#move-your-settings-to-another-pc); the newest 3 are kept), `settings-restore\` (settings brought from another PC, waiting for Stream Studio to open again; their keys are already encrypted for your Windows account) and `secrets.dat`: stream keys, the OBS password, your private publish key, your Twitch, Kick, YouTube and cloud-library sign-ins, and your Kick chat relay address and pairing key, encrypted with Windows DPAPI so only your Windows account can read them. Private web addresses in your scenes (like a Streamlabs widget's) are encrypted the same way. Kept when you uninstall or update. |
| `%LOCALAPPDATA%\StreamStudioData` | The downloaded tools and video engine (`tools\`), the video engine's working files (`engine\`: plugin settings and the web page sources' cache), logs (`logs\`, with keys masked), the temporary copies Stream Studio converts before sending a file to your [cloud library](#keep-a-private-copy-in-your-own-cloud-library) (`runtime\cloud-convert`, deleted once sent), the password-locked settings copy while it's sent or brought here (`runtime\settings-transfer`, deleted straight after) and browser data. The video engine writes its own log, `engine-YYYYMMDD.log` (a new file every 10 MB, kept for 7 days). Kept when you update, so nothing downloads again; removed when you uninstall. |
| `%LOCALAPPDATA%\StreamStudio` | The app itself and Velopack's downloaded update packages. Replaced or cleaned when you update, and removed when you uninstall. |
| `%LOCALAPPDATA%\velopack` | Velopack's installer/update log. |
| `C:\ProgramData\obs-studio-hook` | Game capture's helper files, shared with OBS and Streamlabs. Like OBS, Stream Studio only adds a newer copy there, and never deletes or downgrades anything. |

- Your stream only goes to the platforms you turn on. Other network features include app update checks and
  packages from GitHub when automatic updates are on, the one-time tools download from GitHub (including
  OBS's video engine and game capture's files), the web pages
  your scenes show (like an alerts widget), the [video editor's](#record-streams-save-highlights-and-edit-in-reelforge)
  two optional extras (below) and, once you've typed your Twitch channel name, anonymous
  read-only Twitch chat with its emotes, only while the chat in Studio, the chat window over your game,
  the **Chat overlay** page or the chat box on stream shows it. The chat window gets its emote pictures
  only from Twitch's emote server (`static-cdn.jtvnw.net`). If you configure a private Kick relay, Stream Studio
  also connects to that relay and Azure SignalR while chat is being read. YouTube chat uses Google's API
  after you connect and choose a broadcast. It doesn't connect to TikTok chat. Once you connect Twitch, Kick
  or YouTube, it also talks to their sign-in and channel APIs.
- Once you [connect Twitch](#connect-twitch-once), Stream Studio also talks to Twitch's sign-in server
  (`id.twitch.tv`) and Twitch's API (`api.twitch.tv`), always over a secure connection, and only to sign
  in, to check your sign-in when Stream Studio starts and every hour (Twitch requires that), to ask for your
  viewer count about once a minute while you're live, and to get or change your title on Go Live. Nothing
  goes to them before you connect or after you disconnect. The Client ID of the Twitch app you connected
  through (it isn't a secret), your Twitch account's ID number and your channel's name are saved in
  `settings.json`, and the sign-in itself in `secrets.dat`. Nobody else receives them: Twitch sends your
  sign-in straight to your PC.
- While [alerts](#alerts) listen, Stream Studio also keeps a secure connection open to Twitch's events
  server (`eventsub.wss.twitch.tv`), and asks Twitch's API to send it only your own channel's follows,
  subs, cheers, raids and the other kinds you turned on. It sends nothing else on that connection, and it
  closes when alerts stop listening. Turning a kind off asks Twitch to stop sending it right away. Your
  alert settings are saved in `studio.json`; viewers' names and messages are kept in memory only and never
  written to a log.
- The [recorder](#record-a-sound) only listens to your microphone and your speakers while its window is
  open, and only keeps the part you press **Record** for. That stays in memory until you press **Save
  sound**. Saving keeps a copy in [My recordings](#my-recordings) (next point), makes a temporary copy in
  `%LOCALAPPDATA%\StreamStudioData\runtime\recordings`, adds that to your sounds in `media\` and deletes the
  temporary copy straight away. If a crash ever leaves one behind, the recorder deletes it the next time it
  opens, once it's a day old. The devices you chose are saved in `settings.json`. Nothing you record goes
  online, and the logs only say when the recorder opened, closed and moved on to its next step, never
  anything it heard.
- [My recordings](#my-recordings) keeps each recording you save, and each sound you bring in from your
  soundboard, as a sound file in `%APPDATA%\StreamStudio\recordings`, named by a code rather than by its
  name, next to `library.json`, the list of their names. It's kept when you update or uninstall, and
  Stream Studio never deletes a recording by itself: only **Delete** in My recordings does, and it only
  removes that one recording's file. A minute of sound takes about 11 MB. Using a recording makes a temporary
  copy in `%LOCALAPPDATA%\StreamStudioData\runtime\recordings` and adds that to your sounds in `media\`, the
  same way a file from **Browse** is added, so the recording itself is never touched by the page that uses it
  (a temporary copy a crash leaves behind is deleted the same way). Playing a recording plays it from memory
  and writes nothing. **Import from soundboard** only reads `studio.json` and `media\`, and changes neither.
  A damaged `library.json` is kept next to the original while the sounds are found again from the files.
  Nothing goes online, and the logs only say that a recording was kept, renamed or deleted, and how many,
  never a name or anything a recording holds.
- The video editor ([ReelForge](#record-streams-save-highlights-and-edit-in-reelforge)) works without the
  internet, and keeps its projects, and any speech model it downloaded, in `%APPDATA%\StreamStudio\reelforge`.
  Two optional things use the internet. **Auto captions** download one of two speech models from Hugging Face
  (`huggingface.co`) the first time you use that model, and keep it so it isn't downloaded again. The speech
  engine comes with the editor, and captions only fetch the one version of each model Stream Studio was
  tested with: any other address is refused. **Pasting a link** to a YouTube, TikTok or Instagram video, or to
  a video file, contacts that link's site and the video servers it uses, as a browser would.
- [Makeup and touch-up](#makeup-and-touch-up) finds faces on this PC, inside the video engine. Nothing
  about your face or your picture is sent anywhere or saved: it only works out where a face is, and
  never who it is. The files it uses to find faces come with Stream Studio, so nothing is
  downloaded for them. The look on each camera is saved with your scenes, and the looks you save under
  **My looks** in `face-looks.json`. The video engine's log only says when it started finding faces,
  how long that took and when something went wrong, never anything your camera saw. The software that
  finds faces is an open-source library from Microsoft that can report how it is used. Stream Studio
  switches that off as early as it can and makes no internet connection for it. A few small start-up
  notes about the library itself (no pictures, faces or positions) can still reach Windows' own
  diagnostic events, and what Windows does with those follows your Windows privacy settings (Settings →
  Privacy & security → Diagnostics & feedback). See
  [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) for what it is.
- Stream Studio only reads OBS's and Streamlabs' scene files when you copy or bring over your scenes,
  and never changes them. It checks whether OBS or Streamlabs is open, to warn you before you go live,
  and never closes them.
- The video engine (or your own OBS) sends to Stream Studio on `127.0.0.1` (this PC only) and must use
  your private publish key. With your own OBS, Settings → **Allow OBS on another PC** opens it to your
  home network, but only your other PC (and this one) can send, and the key is still required. Your
  picture and that key cross your network without a secure connection (and, when Stream Studio controls
  OBS on that PC, so do your browser sources' web addresses, like Streamlabs widget links), so use it
  only on a home network you trust.
- Stream Studio talks to its video engine over a private connection on this PC that only your Windows
  account can use.
- The overlay server only listens on `127.0.0.1`, and its URL contains a secret token. If that URL ever
  leaks (for example, on screen) while you use your own OBS, use **Reset overlay link** on the OBS setup
  page, then set up OBS again.

## Problems and logs

If something goes wrong, Stream Studio writes it to a log on this PC and, when it or its video engine
stops unexpectedly, saves a short note about it. **Nothing is ever sent anywhere.** Keys are hidden,
and alert names and messages, chat text and anything your camera saw are never written down.

Open **Settings**, then **Help**, then **Problems and logs**:

- **Save a note when something stops unexpectedly** switches the notes on or off.
- **Keep notes and logs for** 7, 14 or 30 days. Stream Studio never deletes a log less than 30 days old when it starts, then trims the notes, its logs and the video engine's logs to the number you picked.
- **Write extra detail** adds more steps to the log (and to the video engine's log) to help find a problem. Keys are still hidden, and it all stays on this PC. Turn it off again when you're done: logs get bigger.
- **Copy help info** copies a short summary (versions and recent log lines, keys hidden) to share when you ask for help.
- **Save a problem report** (or **Try again** if saving didn't work) saves a zip where you choose, named like "Stream Studio problem report 2026-11-25.zip". It holds only the notes, the app's logs, the video engine's logs and crash files, and the help info text, for the days you chose to keep, newest first, up to 20 MB of text (if there's more, older files are left out and a small note in the zip says how many). Keys are masked again as it goes in. Your full settings file, unmasked keys, scenes, pictures, videos and News scripts are never included; the help info may contain selected settings and your configured destinations' server URLs, so review it before sharing. It is saved only where you pick and nothing is sent. It isn't a change, so it isn't in the Undo list.
- **Open notes folder** and **Open log folder** show the files; **Delete all notes** removes the notes.
- If the last time Stream Studio ended unexpectedly, a small message at the top says so, with **See help info** and **Dismiss**.
## Troubleshooting

| Problem | What to do |
|---|---|
| "Port 1935 is already used by another program" | Another RTMP server is running (a Docker relay, or another streaming program). Stop it, or choose port 1936 in Settings (with your own OBS, set up OBS again afterwards). |
| TikTok says the key was rejected | TikTok keys change every session. Paste the new key, then click **Apply now** (or it's used next time you go live). |
| A platform keeps retrying | Open its card to see the reason. Check the key and server URL. Only one program can use a stream key at a time. |
| "Couldn't make a secure connection to Twitch" (or another platform) | Stream Studio couldn't check that it was really talking to the platform, so it sent nothing, not even your key. Check that your PC's date, time and time zone are right (Windows Settings → Time & language → Date & time → **Sync now**). Some networks (often in hotels, cafés or schools) block secure connections: try another network. If you changed the platform's server, check it under **Advanced** on its card on Go Live (Twitch and YouTube have **Reset to default**). If the card says to close Stream Studio and open it again, Stream Studio couldn't get ready to check the platform (it saves a small file in its own folder for that): reopen it, and if it keeps happening, check that your disk isn't full. Stream Studio keeps trying by itself, and never sends your key without a secure connection. |
| A platform's card says "This server isn't secure" | People on the same network could see your stream key. For Twitch or YouTube, click **Use the secure server**. For Kick, copy the Stream URL again from Kick's Creator Dashboard (it starts with `rtmps://`) and paste it under **Advanced** on Kick's card. For a custom platform, use its `rtmps://` address if it offers one. |
| A platform's card says "Your stream still uses the server that isn't secure" | You switched to the secure server while live. Click **Apply now** on that card: it reconnects that platform for a few seconds. Or leave it, and the secure server is used the next time you go live. |
| A platform's card says "Remove the user name and password from the server address" | Stream Studio can't keep the connection secure with them in it, so it doesn't send anything to that server. Under **Advanced** on that card, delete the part before the `@` (and the `@` itself) from the server address. Twitch, YouTube and Kick never need them: your stream key is enough. |
| OBS on another PC can't send to Stream Studio (My own OBS) | In Settings, check that **Allow OBS on another PC** is on and says **Only your other PC and this PC can send to Stream Studio.** If Stream Studio can't find your other PC by its name, type its address instead (one that looks like 192.168.1.20). In OBS on that PC, the Server must be the one Settings shows under **Server for OBS on your other PC**. If Windows asks about the firewall, allow Stream Studio. See [OBS on another PC](#obs-on-another-pc). |
| TikTok looks choppy, or you see "Your PC can't keep up" | Choose **Light** vertical quality in Settings, make sure a graphics-card encoder is detected, or choose a lighter [Stream quality](#stream-quality). |
| The stream stutters while you play, with **Sharp and smooth** | 1080p at 60 frames a second is a lot of work, especially when your processor (x264) makes the video. Pick **Recommended** or **Smooth motion** in [Stream quality](#stream-quality). |
| The sidebar says **Video engine: Not working** | Click **Try again** on the banner or in Settings → **Video engine**. The message says what went wrong; for example, if the video engine's files are missing or damaged, download it again from Setup. If it keeps happening, the video engine's own log is `engine-YYYYMMDD.log` in `%LOCALAPPDATA%\StreamStudioData\logs` (crash details go in its `engine-crashes` folder). |
| "Windows needs the latest Microsoft Visual C++ runtime for the video engine" | Install it from [aka.ms/vs/17/release/vc_redist.x64.exe](https://aka.ms/vs/17/release/vc_redist.x64.exe) (Microsoft's official download), then click **Try again**. |
| "The video engine stopped unexpectedly and was restarted" | Stream Studio started it again by itself, with your scenes; if you were live, it went live again. Nothing else to do. If it keeps happening, see the row above. |
| The video engine download fails | Check your internet connection and try again, or download `OBS-Studio-32.2.2-Windows-x64.zip` from [OBS's GitHub release](https://github.com/obsproject/obs-studio/releases/tag/32.2.2) on another PC and use **I already have the zip** in Settings → Streaming tools. |
| A source says **Camera not found: pick your camera** | Stream Studio can't find that camera: it was unplugged, or another app is using it (close OBS, Zoom, Teams or your camera's own app). Click the note, pick your camera and click **Save**. With your own OBS, if you fixed it in OBS instead, the note goes away the next time you open Studio. |
| A Stream Deck button does nothing | Use the Stream Deck's **Hotkey** action with a key that's set on the [Shortcuts](#shortcuts-and-stream-deck) page, and check that the page doesn't say another app or another shortcut already uses it. Scene and show-or-hide keys only work while the video engine (or your own OBS) is running. Sound keys only work while you're live, or while you test them (see [Sound keys](#sound-keys)). The Stream Deck's **OBS Studio** buttons only work with your own OBS. |
| Stream Studio can't connect to OBS (My own OBS) | Click **Start OBS** if it's closed. Otherwise make sure OBS's WebSocket server is enabled (Tools → WebSocket Server Settings), the port is 4455 and the password is right, or click **Set up OBS for me** on the OBS page. |
| OBS says "Authentication Failure: Failed to authenticate Twitch … error: 400" when it starts (My own OBS) | It's an old Twitch sign-in saved in OBS, and it doesn't affect your stream. Click **OK** on the popup, then on the OBS page click **Close OBS and fix it** under **Fix the OBS sign-in popup** (see [Fix the OBS sign-in popup](#fix-the-obs-sign-in-popup)). |
| **Restart OBS** or a fix that closes OBS doesn't finish (My own OBS) | Stream Studio never forces OBS closed. If OBS is showing a message or a window like Settings, Stream Studio says which one and brings it to the front: click **OK** or close it, then try again. If it says more than one copy of OBS is open, close the extra one. Nothing closes OBS while you're streaming or recording. |
| OBS is still open after you quit Stream Studio (My own OBS) | Stream Studio only closes the OBS it opened itself, and never while OBS is streaming, recording or waiting for an answer: it says why after it quits. Close OBS yourself. If OBS should have closed, check that **Close OBS when I quit Stream Studio** is on in Settings → **App**. |
| Stream Studio keeps running after you close the window | **When I close the window** in Settings → **App** is set to **Keep it running in the tray**. Right-click the Stream Studio icon next to the clock and choose **Quit**, or change the setting to **Quit Stream Studio**. |
| The chat window doesn't show over your game | Set the game's display mode to **Fullscreen (Windowed)** (or borderless) or **Windowed**: a game in exclusive full screen can cover it. If it's closed, click **Open chat window** on the chat in Studio or the **Chat overlay** page (**Ctrl+Alt+C** only works while it's open). |
| **Ctrl+Alt+C** doesn't lock or unlock the chat window | The shortcut only works while the chat window is open. If it's open, open the **Shortcuts** page: if it says another app already uses that shortcut, pick another key for **Lock/unlock chat window**. You can also click **Unlock chat window** or **Lock chat window** on the chat in Studio or the **Chat overlay** page, or right-click the Stream Studio icon next to the clock. |
| The mouse wheel doesn't scroll the chat window | Unlock it first (**Ctrl+Alt+C**, or **Unlock chat window** in Stream Studio): while it's locked, the wheel goes to your game. Then check that **Scroll inactive windows when I hover over them** is on in Windows Settings → Bluetooth & devices → Mouse. |
| The chat window closed when you closed Stream Studio | Closing Stream Studio closes the chat window too. Minimize Stream Studio instead, or set **When I close the window** in Settings → **App** to **Keep it running in the tray**. The next time Stream Studio opens, the chat window opens again where you left it. |
| The chat in Studio says viewers can see the chat window | A scene shows the whole screen the chat window is on (display capture), and Windows couldn't leave the chat window out. Move the chat window to another screen, or show your game with game capture or window capture instead. |
| "Stream Studio is still closing from last time" | You opened Stream Studio while it was still closing. Click **Yes** to keep waiting: it opens as soon as the old copy has closed. If it keeps happening, restart your PC and send the logs from `%LOCALAPPDATA%\StreamStudioData\logs`. |
| The stream quality buttons are greyed out | They only work while the video engine is running (or Stream Studio is connected to your own OBS on this PC), and never while you're streaming or recording. Stop first, then try again. |
| There's no live picture, or Studio says "Your OBS can't …" | Check that the sidebar says **Video engine: Ready** (with your own OBS: that OBS is open and connected). The picture also pauses while Stream Studio is minimized or you're on another page. If Studio says your OBS can't do something, update OBS from [obsproject.com](https://obsproject.com) (Studio needs OBS 28 or newer). |
| The sidebar says **Setup needed** after an update | Updates keep the streaming tools and video engine, so this only happens if they were removed or damaged. Click it, or click **Install streaming tools** on Go Live. |
| A camera or capture card says **Camera in use** (or **Capture card in use**) | Another app is using it: only one app at a time can. Close the camera in that app, or close the app (OBS, Streamlabs, Zoom, Teams, Discord or the camera's own app), then click **Try again**. If that app is TikTok LIVE Studio, show your camera there with the [camera window](#camera-window-share-your-camera-with-tiktok-live-studio) instead. |
| TikTok LIVE Studio doesn't list **Stream Studio camera** | The camera window has to be open: press **Pop out camera window** on the **Camera window** page, or right-click the Stream Studio icon next to the clock and choose it there. Then pick it again in the settings of the **Window capture** source in TikTok LIVE Studio. |
| The camera window is black, in TikTok LIVE Studio or on screen | Open the **Camera window** page: it says why. If another app is using your camera (often TikTok LIVE Studio itself, when the camera is added there too), remove the camera from that app, then press **Try again**. The camera window needs the built-in video engine: check that the sidebar says **Video engine: Ready**. |
| The camera looks blurry on TikTok | Make the camera window bigger: press **Large** on the **Camera window** page, or drag its edges. TikTok LIVE Studio shows it at the size it is on your screen. |
| A game says **Game blocks capture** | The game (often its anti-cheat) doesn't let apps capture it this way. Click **Show the game's window instead** or **Show your whole screen instead**. |
| Makeup and touch-up doesn't show | Nothing shows while your face can't be found, so keep it in view and well lit (a small, far-away face may not be found). Check that the effect is **On** in **Effects…**, that **Makeup** is on in the card on Go Live or Record, that **Strength of the whole look** isn't at 0% and that something is ticked, and that you're using the built-in video engine (see [Makeup and touch-up](#makeup-and-touch-up)). If Stream Studio says it **couldn't start looking for faces**, install Stream Studio again. If it says it **ran into a problem**, quit Stream Studio and open it again (turning the effect off and on in **Effects…** doesn't make it try again). |
| The stream or recording stutters with makeup on | Lower **How often it looks for your face** under **Following your face** in the effect's settings (4 to 30 times a second, 20 to start with), or switch makeup off. |
| A game shows up black | Check that it's on screen, and try **Any full-screen game** with the game in full screen. A few games that use Vulkan graphics show up black: add those with **A window or app** instead. |
| Go Live says Streamlabs or OBS Studio is open | They can hold your camera and your graphics card's video encoder, which can make your stream stutter. Close them before you go live if you can. Stream Studio never closes them for you. |
| Soundboard sounds aren't on stream | Check that the soundboard is set to **On stream**, that the scene has the **Stream Studio overlay**, and that the overlay isn't muted under **Sound** in Studio. With your own OBS, also check that the overlay browser source has **Control audio via OBS** ticked. |
| A sound's key does nothing | Sound keys work while you're live, for a minute after your stream stops, and while you test them: click **Test keys** on the **Soundboard** page or in the pop-out soundboard to try them. If it still does nothing, open the sound's **✏️ Edit**: if it says another app or another shortcut already uses the key, pick another one, like Ctrl+Alt and a number. |
| Your game doesn't get a key while you're live | One of your sounds uses that key, and while your sound keys are on, only Stream Studio gets it. Give that sound another key with **✏️ Edit**, like Ctrl+Alt and a number. |
| The pop-out soundboard doesn't show over your game | Set the game's display mode to **Fullscreen (Windowed)** (or borderless) or **Windowed**: a game in exclusive full screen can cover it. If it's closed, click **Pop out** on the **Soundboard** page, or right-click the Stream Studio icon next to the clock and choose **Pop out soundboard**. |
| The pop-out soundboard closed when you closed Stream Studio | Closing Stream Studio closes it too. Minimize Stream Studio instead, or set **When I close the window** in Settings → **App** to **Keep it running in the tray**. The next time Stream Studio opens, the pop-out soundboard opens again where you left it. |
| Nothing new opens when you click **Record** | Only one recorder can be open at a time, so **Record** brings the open one to the front. Look for **Record a sound** on top of your other windows, or close it with **×**. |
| The recorder says **I didn't hear anything** | Check that the devices you want are ticked and that their bars move when you make a sound. If the microphone's bar stays still, check that it isn't muted, and that Windows lets desktop apps use it: the recorder's **Open Windows settings** button opens that page. Then record again. |
| The recorder says **Another app is using this device on its own** | That app has taken the device for itself, so Stream Studio can't listen to it. Close that app, or pick another device in the list. |
| Your recording has an echo | The microphone is hearing your speakers. Use headphones, or untick **Microphone (input)** or **Speakers or headphones (output)**. |
| **My recordings** has nothing in it | Only recordings you save from 0.14.0 on are added by themselves. To bring in the sounds that are already on your soundboard, open **My recordings** and press **Import from soundboard**. Sounds on Alerts, Goals, Timers and Screens aren't brought in. |
| **Import from soundboard** says some sounds were skipped | Their sound files are missing or can't be read, for example because a file in `%APPDATA%\StreamStudio\media` was removed or damaged. The ones that could be read are in My recordings, and nothing on your soundboard was changed. |
| My recordings says **There isn't enough room on the drive** | A recording takes about 11 MB a minute. Free some room on the drive that holds your `%APPDATA%` folder (usually C:), or **Delete** recordings you don't need in My recordings: Stream Studio never deletes them for you. |
| A message says a recording **couldn't be saved in My recordings** | The sound was still added where you pressed **Record**. Free some room, or check that Windows lets Stream Studio use `%APPDATA%\StreamStudio\recordings`, then record it again. |
| A recording says **No preview**, or **Play** makes no sound | Only WAV sounds can be played in My recordings: an MP3 or OGG sound from your soundboard says **No preview**, but **Use** still adds it. Otherwise, **Play** uses the speakers or headphones Windows uses now, so check that's where you're listening and that the volume is up. |
| Twitch's developer site won't let you register an app (only if you use your own Twitch app) | Turn on two-step login on Twitch first ([twitch.tv/settings/security](https://www.twitch.tv/settings/security)), then reload the developer site. If it says the name is taken, add a number to it. |
| The Twitch page says that isn't a Client ID, or Twitch doesn't know it (only if you use your own Twitch app) | Press **Manage** next to your app on Twitch's developer site, copy the **Client ID** (not the Client Secret) and paste it again. |
| The Twitch page says your app is set to "Confidential" (only if you use your own Twitch app) | Twitch can't change that later. Register a new app with **Client Type** set to **Public**, and paste its Client ID. |
| The Twitch page says "Twitch isn't accepting Stream Studio's app right now" | Wait a minute and press **Connect Twitch** again. If it keeps happening, install the latest Stream Studio, or connect through [an app of your own](#use-your-own-twitch-app-advanced) in the meantime, and tell us on the project's **Issues** page on GitHub. |
| Go Live says **Connect Twitch again to see viewers** | Your Twitch sign-in ran out or was taken back. Open **Twitch** in the menu, click **Connect Twitch again** and approve the new code. |
| Go Live says **Twitch doesn't show you live yet** | You've been live for 5 minutes, but Twitch doesn't list your stream. Check that Twitch's card under **Platforms** on Go Live says **Live**, and that its stream key is right. |
| The chat window doesn't show your viewer count | It only shows while you're live with Twitch connected, and only while Windows leaves the chat window out of screen captures. If Windows can't, your viewer count is still on Go Live and in the sidebar. |
| The tools download fails | Check your internet connection and try again, or use **I already have the zip** in Settings → Streaming tools. |
| Anything else | Settings → **Copy diagnostics** copies a report with every key masked. Logs are in `%LOCALAPPDATA%\StreamStudioData\logs`. |

**Stream from a server instead** (My own OBS): if your home upload can't handle several platforms, run
an RTMP relay (a Docker one, or another streaming program) on a hosted server and point OBS at it. It can
forward to the platforms for you. The built-in video engine only sends to Stream Studio on this PC.

## For developers

Stream Studio is a WPF app that hosts a Blazor Hybrid UI (Fluent UI Blazor) in WebView2, targeting
.NET 10 (`net10.0-windows10.0.19041.0`). WPF gives it a real Windows app (tray icon, global hotkeys,
file drops, single-instance), Blazor gives it a modern, accessible UI, and the same HTML/CSS renderer
draws both the overlay viewers see and the in-app preview. A slim ASP.NET Core host in the same process
serves the overlay on `127.0.0.1` and shares one set of services with the UI.

| Project | What it does |
|---|---|
| `src/StreamStudio.App` | The WPF shell, Blazor pages, tray icon, hotkeys and app host, plus the chat window over a game (`GameChatWindow`, a plain WPF window with no web view) and the pop-out soundboard (`GameSoundboardWindow`), which share `Shell/Windows/OverlayGameWindow` and `Shell/ChatWindowNative`, and the camera window (`Shell/CameraPopOutWindow`, a plain Win32 window with a fixed window class so TikTok LIVE Studio's window capture finds it again, painted with GDI from the engine's frames on its own thread by `Shell/CameraWindowHost`). All three are shown and hidden through `Shell/ReconcilingWindowHost` and share the Windows calls in `Shell/User32`. `Components/Studio/FaceLookEditor` is the Makeup and touch-up editor and `QuickMakeupCard` the switch on Go Live and Record. |
| `src/StreamStudio.Core` | Settings, secrets (DPAPI), media library, studio model, tools download, relay engine (MediaMTX + one FFmpeg per platform), read-only chat (`Chat/`: `IChatFeed` merges every platform's chat into one list, each message tagged with its platform, with one connection per platform shared by the chat panel, the chat window over a game (`ChatWindow`, with its emote pictures in `EmoteImages`), the Chat overlay page and the overlay; Twitch, read anonymously in `TwitchChat/`, is its only source for now) and OBS: the WebSocket client, the Studio service (scenes, sources, layout, audio and live picture through `IObsStudio`, `IObsAudio` and `IObsPreview`), stream quality (`IObsQuality`), OBS's profile files (`IObsProfile`) and starting/closing OBS (`IObsProcess`). `Engine/` starts and watches the built-in video engine (`IEngineSupervisor`), reads its preview, asks it for the camera window's frames (`IEngineFrameFeed`) and keeps chat from other sites off TikTok's picture (`TikTokChatGuard`). `FaceLooks/` keeps the saved makeup looks (`FaceLookLibrary`, `FaceLookFiles`) and adds, removes and switches the makeup effect on the cameras in the picture (`FaceLookFilter`, `QuickMakeup`); every word the editor shows is in `Presentation/FaceLooks/FaceLookWords`. `Camera/` decides what the camera window shows and remembers it (`ICameraWindow`). Pages only talk to these interfaces and the presenters in `Presentation/`. |
| `src/StreamStudio.Engine` | The built-in video engine: a windowless x64 process that runs libobs 32.2.2 (the engine inside OBS Studio) through P/Invoke, answers the app over a named pipe the way obs-websocket 5 would, streams to the relay's ingest and writes the live preview into shared memory, and the camera window's frames into another piece of shared memory (`Runtime/FrameFeedRenderer`). `Makeup/` is the Makeup and touch-up video filter (`streamstudio_makeup`): a worker of its own finds the faces with two models (run through ONNX Runtime on the CPU), and the filter draws the look with its own shader. |
| `src/StreamStudio.Engine.Contracts` | What the app and the engine share: the pipe protocol, the preview's shared-memory layout, the engine's exit codes and the makeup look (`FaceLooks/`, where `FaceLookSchema` lists every setting once). |
| `src/StreamStudio.Overlay` | The overlay server (HTTP + WebSocket) and renderer, shown on stream as a browser source (in the video engine or OBS) and in the in-app preview. |
| `tests/*` | Unit tests (`StreamStudio.Engine.Tests` checks the libobs bindings' struct layouts against the 32.2.2 headers, the pipe protocol and the request handlers), plus opt-in integration tests (real MediaMTX/FFmpeg, the real engine, Playwright with Microsoft Edge, and every way of quitting the built app). `StreamStudio.TestGame` is a tiny Direct3D 11 "game" for the game capture test, and `StreamStudio.VelopackUpdateTestApp` is a stand-in app for the update test. |

It needs Windows, the .NET 10 SDK, PowerShell 7, and Node.js 22.12 or newer with npm. Run these from the repo root:

```powershell
dotnet build StreamStudio.slnx
dotnet test --solution StreamStudio.slnx
dotnet run --project src/StreamStudio.App
```

Building the app also runs `build\reelforge.ps1`: it downloads the owner's editor at pinned commit
`bf4333ae27c0bc75c84cbf17dd30eb733d36bda3`, restores its lockfile (without running any package install
scripts), adds the local-file import bridge and captions guard, disables ReelForge's independent web
update worker inside the local host, and builds the editor into
`artifacts\reelforge\dist`. The guard (`build\ReelForgeCaptionGuards.ts`, tested by
`reelforge-caption-guards.test.mjs`) keeps captions on the speech engine bundled with the editor instead of
a public CDN, and redirects each speech model's request to one reviewed version, still stored under the
name the engine looks for, so captions keep working offline once a model is downloaded. Later builds reuse
the result until the pin, bridge or guard changes. Build and publish both include those assets under
`reelforge\`; the installed app does not download the editor at runtime. ReelForge's licence and
third-party notices are included at the root of that directory. Dependency licences and corresponding Mediabunny source are included
under `reelforge\licences`. Internet access is needed for the first build, not for ordinary editing.

Recording checks are in `Core.Tests\Recording\StreamRecordingTests` and `Core.Tests\Settings\RecorderSettingsTests`.
A clip reads only the recording's box headers and parses just the fragments near the end (`FragmentedMp4`);
`FragmentIndex` keeps what an earlier clip found, so later clips in the same stream only read what was recorded
since, and it holds only the last configured window's fragments however long the stream runs. A clip with a
post-trigger period waits while the stream continues recording, then snapshots the configured pre/post window
under one clip request.

Quitting always ends. As soon as a quit is asked for, `ExitWatchdog` is armed with `QuitPlan.EndBy` (10
seconds, 4.5 when Windows signs out), so the wait for ReelForge to save counts too, and Stream Studio has
always ended before an update or uninstall stops waiting for it (12 seconds, `SingleInstanceHandoff.DefaultWait`).
If ReelForge keeps Stream Studio open, the watchdog is disarmed. The clean-up is waited for at most
`QuitPlan.HardCap`, and less when ReelForge took a while (`QuitPlan.CleanUpWait`), so the last steps still
finish in time. The watchdog waits on a thread of its own, so a frozen window or a busy thread pool can't hold
it up. If the quit is still stuck then, it logs "Closing took longer than…" and ends the process with exit
code 2. The helpers' kill-on-close job then ends the engine, MediaMTX and FFmpeg. Once `Main` has finished,
anything that would keep the process running (a stray thread, say) ends it within 3 seconds. `WindowStallLog`
asks the window for a moment once a second and logs "The window hasn't answered for…" and "…answered again
after…" when it stops answering for 5 seconds or more (`StallWatch` decides), so a freeze can be matched
with the lines around it.

Go Live (redrawn every second) and Studio ask `StreamingAppDetector` whether OBS or Streamlabs is open while
they draw. One look counts for 3 seconds. It takes the names Windows lists, and opens only programs named like
OBS or Streamlabs, reading OBS's folder with one `QueryFullProcessImageName` call. Reading every program's
modules instead (`Process.MainModule`) took most of a second on the window's thread when one program was stuck
starting, because .NET retries 50 times. That kept the window too busy to quit on time and made Windows
report it as "Not responding".
The opt-in `IntegrationTests\Recording\StreamRecordingIntegrationTests` uses real media tools to check
configured short clips, exact five-minute clips, sound, incomplete final fragments, concurrent requests, and capture.
Set `STREAMSTUDIO_INTEGRATION=1`, `STREAMSTUDIO_TEST_FFMPEG`, and `STREAMSTUDIO_TEST_FFPROBE`.
`ReelForgeIntegrationTests` additionally needs `STREAMSTUDIO_TEST_REELFORGE_DIR` pointing at the built
app's `reelforge` folder; it uses headless Edge to import a recording offline and reload the saved project.

- Set `STREAMSTUDIO_DATA_ROOT` to a scratch folder to run with separate settings and media (it also
  skips the "Start with Windows" registry entry). A copy started like this shows no message boxes: they
  only go to its log, because a message box's sound could be heard on a stream that's live on the same
  PC. Velopack keeps its files (its log and downloaded updates) in that folder too, never with the
  installed app's. It never looks for OBS in the registry or Program Files: it only uses the OBS folder
  chosen in Settings (`Obs.ObsPath`), and it only edits OBS's settings when that OBS is portable (it has a
  `portable_mode.txt` next to it). Point it at a portable OBS and set
  `STREAMSTUDIO_OBS_EXTRA_ARGS=--portable --multi` (extra arguments, split on spaces) so testing never
  touches the OBS you stream with. Give that OBS its own WebSocket port and password, and pick another
  ingest port in Settings if 1935 is in use.
- **The video engine.** A build copies `StreamStudio.Engine.exe` into the app's `engine\` folder (packaging
  publishes it there as one self-contained file). libobs finds its plugins and data relative to the
  program that loads it, so before each start the app copies the engine's own files (only
  `StreamStudio.Engine*`) next to `obs.dll` in `tools\obs\32.2.2\bin\64bit` and runs it from there. It
  runs with no window, inside a Job Object so it never outlives the app, and talks to the app over a
  named pipe only the current user can open. It loads OBS's modules one by one from
  `ToolManifest.EngineModules` (image-source, obs-browser, obs-ffmpeg, obs-filters, obs-nvenc,
  obs-outputs, obs-text, obs-transitions, obs-x264, text-freetype2, win-capture, win-dshow and
  win-wasapi), never obs-websocket, frontend-tools or scripting. The download unpacks only libobs, those
  modules, the browser source's Chromium and game capture's eight helper files (`graphics-hook32/64.dll`,
  `get-graphics-offsets32/64.exe`, `inject-helper32/64.exe` and `obs-vulkan32/64.json`, each pinned by
  SHA-256 in `GameCaptureFilePins` and checked with Authenticode). OBS's own program, its UI plugins and
  the virtual camera are left out. Engines installed by 0.3 don't have the helper files, so
  `EngineSupervisor` fetches them (about 1 MB) from the same pinned zip with HTTP range requests
  (`HttpRangeStream`) the next time the engine starts. Before win-capture loads, `GameCaptureHooks`
  works out what OBS's own start-up code (`init_hook_files`) would do with the hook folder it shares
  with OBS and Streamlabs, `C:\ProgramData\obs-studio-hook`. It lets that code run only when it would
  leave the Khronos Vulkan registry keys alone (the layer is already registered) and never replace a
  newer shared hook. Otherwise it keeps `obs-vulkanNN.json` aside, so win-capture leaves the shared
  folder and the registry untouched, and game capture uses the engine's own copy of the hook. Stream
  Studio never writes the Vulkan registry keys. Its log is `engine-*.log` in the logs folder.
- **Where the tools live.** Tools, the engine, logs, the engine's cache and WebView2 data are in
  `%LOCALAPPDATA%\StreamStudioData` (`AppPaths.LocalRoot`), outside the folder Velopack replaces.
  Running a newer Setup.exe renames the old `%LOCALAPPDATA%\StreamStudio` to
  `StreamStudio.<16 characters>` and installs fresh, so `ToolDataMigration` moves the old tools from
  there in Velopack's after-install hook, without reading them (the hook only has 30 seconds). It moves
  only folders that look like Stream Studio's own and never removes anything else. Uninstalling removes
  `StreamStudioData`.
- **The tools check when Stream Studio opens** (`ToolDataMigration.CheckAtStartup`). Only the copy that
  holds the single-instance lock runs it, before it starts any tools. So opening Stream Studio again
  while it's in the tray (even live) or still closing never moves, reads or deletes the tools the open
  copy is using. The check moves anything left in the old place, then quickly checks each tools folder:
  `installed.json` is for this version and download, and the files it lists are there. It doesn't read
  those files; ToolsManager checks their fingerprints in the background and offers **Repair**. It
  deletes a tools folder only when it definitely doesn't match and nothing is using it. The folder is
  renamed to `*.ss-remove-*` first, and the next start finishes a deletion that didn't complete. If
  something can't be read just then (a virus scan, say), it keeps the folder and logs a warning. It
  reads whole files only before deleting an old copy that's still in the old place when the new place
  already has the tools, which happens once at most. The log has what it did (moved, deleted, skipped,
  failed, with paths only) on lines starting "Startup tools check".
- Set `STREAMSTUDIO_OBS_CONFIG_DIR` to a folder laid out like `%APPDATA%\obs-studio` (scene collections in
  `basic\scenes`, plus `global.ini` or `user.ini` naming the current one under `[Basic]
  SceneCollectionFile`) to test **Copy my scenes** with made-up scenes. With `STREAMSTUDIO_DATA_ROOT` set,
  the import never reads `%APPDATA%\obs-studio`: it only uses that folder or a portable OBS's.
- The OBS tests talk to `FakeObsServer` (`tests/StreamStudio.Core.Tests/Obs`), an in-process
  obs-websocket v5 server on `127.0.0.1`. It can behave like OBS 29.1.3 with obs-websocket 5.2.3 or like
  OBS 31.1 with 5.6.2, and many Studio tests run against both. `SetInputSettingQuietly` changes a
  source's settings the way OBS's own settings window does without announcing it, like OBS 29; tests
  send `InputSettingsChanged` themselves to act like OBS 30.1 and newer.
- The integration tests are skipped unless `STREAMSTUDIO_INTEGRATION=1`. The relay tests also need
  `STREAMSTUDIO_TEST_MEDIAMTX`, `STREAMSTUDIO_TEST_FFMPEG` and `STREAMSTUDIO_TEST_FFPROBE` (paths to
  `mediamtx.exe`, `ffmpeg.exe` and `ffprobe.exe`). The tools tests use `STREAMSTUDIO_TEST_MEDIAMTX_ZIP`
  and `STREAMSTUDIO_TEST_FFMPEG_ZIP` (the official release zips), plus `STREAMSTUDIO_TEST_CUSTOM_FFMPEG`
  if your `ffmpeg.exe` isn't next to the FFmpeg zip.
- The built-in engine test (`Engine/BuiltInEngineIntegrationTests`) also needs `STREAMSTUDIO_TEST_OBS_ZIP`,
  the official `OBS-Studio-32.2.2-Windows-x64.zip`, plus the MediaMTX and FFmpeg zips above. It installs
  all three into a temporary folder and starts the engine with test sources only (no camera, microphone
  or desktop audio). It then goes live with x264 through the relay to a local MediaMTX that stands in
  for Twitch, and uses ffprobe to check the picture, the sound, the 2-second keyframes and the bitrate.
  Finally it checks that the engine quits cleanly and that no stream key reaches the logs. It takes about
  35 seconds.
- The quit-path tests (`Shell/QuitPathsIntegrationTests`) check that every way of quitting closes
  everything Stream Studio started, and nothing else. They cover the X (asked once, then remembered), the
  X while live, the tray's Quit, the taskbar's Close window, Alt+F4, signing out of Windows while live,
  Update and restart while live, starting again while the last copy is still closing, starting again
  after Task Manager ended it, and a quit whose window freezes (`STREAMSTUDIO_TEST_STUCK_QUIT=1`, which
  only a copy with `STREAMSTUDIO_DATA_ROOT` set looks at): it must end itself, with exit code 2, once
  `QuitPlan.EndBy` has passed, and take everything it started with it. They need the same three zips as
  the engine test and a Release build of the app (or `STREAMSTUDIO_TEST_APP_DIR` set to a built app
  folder). Each test runs a copy of the app on a
  hidden desktop, with its own data folder, profile folders and ports in `127.0.0.1:19500-19599`, so the
  installed Stream Studio, OBS and Streamlabs are never touched. The own-OBS tests start small portable
  OBS copies (OBS's websocket is played by `FakeObsServer`), plus stand-ins for an OBS you opened yourself
  and for Streamlabs' `obs64.exe` and `obs-browser-page.exe`. They check that only the OBS Stream Studio
  opened is closed, and never while it's streaming, recording or waiting for an answer. They take about
  5 minutes. Set `STREAMSTUDIO_KEEP_E2E=1` to keep the test folder (logs and settings).
- The integration tests run one at a time (the test assembly turns off xUnit parallelization) because
  they start real MediaMTX, FFmpeg and Edge processes on local ports. A full run takes about a minute
  and a half, plus about 5 minutes for the quit-path tests. The MediaMTX copies they start listen on
  `127.0.0.1` only.
- Set `STREAMSTUDIO_SHOTS_DIR` to a folder to keep the screenshots the Playwright overlay tests take
  (they go in its `overlay` subfolder), the ones the quit-path tests take of the close questions and
  Settings → App, and the screenshot tour's (below).
- `STREAMSTUDIO_DEVTOOLS_PORT=<port>` opens the WebView2 DevTools protocol on that port for test
  copies (with `STREAMSTUDIO_DATA_ROOT` set), so UI tests can drive the app (for example with
  Playwright's `ConnectOverCDPAsync`). Other programs on this PC can control the test copy while it is enabled.
- Set `STREAMSTUDIO_SLOBS_CONFIG_DIR` to a folder laid out like `%APPDATA%\slobs-client` (a
  `SceneCollections` folder with `manifest.json` and the collection files) to test **Copy from
  Streamlabs** with made-up collections. With `STREAMSTUDIO_DATA_ROOT` set, it never reads the real
  `%APPDATA%\slobs-client`. Stream Studio only ever reads OBS's and Streamlabs' files (shared, so they
  can stay open) and never writes to them.
- The 0.4 end-to-end tests (also opt-in with `STREAMSTUDIO_INTEGRATION=1`, and most need
  `STREAMSTUDIO_TEST_OBS_ZIP`) only use ports on `127.0.0.1`, so Windows Firewall never asks:
  19600-19699, or another block of 100 up to 19999 when `STREAMSTUDIO_TEST_PORT_BASE` moves a run
  there (19700-19799 is the Twitch API and EventSub stand-ins' and 19800-19899 the chat stand-in's;
  `STREAMSTUDIO_TEST_PORT_COUNT` narrows the range). They
  never open a real camera, microphone or capture card:
  - `Engine/GameCaptureE2ETests` builds `tests/StreamStudio.TestGame`, a tiny Direct3D 11 window that
    draws known colours, and checks the captured picture pixel by pixel, 64-bit and (when a 32-bit
    `dotnet.exe` is installed) 32-bit. It compares the shared hook folder (files, versions and
    permissions) and the Vulkan and Run registry keys before and after. `MeasuresGameCaptureAt1440p60`
    measures CPU and GPU use with `STREAMSTUDIO_PERF=1` (and writes them to `STREAMSTUDIO_PERF_OUT`).
  - `Engine/BuiltInEffectsIntegrationTests` checks a green screen in the program output by pixel and
    that it's saved.
  - `Engine/ObsReimportE2ETests` brings over changes from a made-up OBS folder and checks that **Undo**
    restores the scenes byte for byte. `Streamlabs/StreamlabsImportE2ETests` copies a made-up Streamlabs
    collection with fake widget tokens into the real engine (without its devices), and checks the tokens
    never reach the saved scenes or the notes, the app is only given the name "Streamlabs alert box",
    and the Streamlabs folder isn't changed.
  - `Engine/CameraBusyE2ETests` makes the engine report a busy camera (`STREAMSTUDIO_TEST_DSHOW_BUSY_HOOK`)
    and checks the friendly message and **Try again**.
  - `Tools/VelopackToolMigrationE2ETests` packs two versions of `tests/StreamStudio.VelopackUpdateTestApp`
    with a separate package ID (`SSUpdateTest040`), installs the first into a temporary folder with fake
    `APPDATA` and `LOCALAPPDATA`, runs the second's Setup.exe over it and checks the tools were moved to
    `SSUpdateTest040Data` with their hashes intact. It also checks that the new version's first start
    only checked the tools quickly (without reading them) and kept them, so nothing downloads again. It
    uninstalls the test app at the end and deletes the log Velopack keeps for it in the real
    `%LOCALAPPDATA%\velopack` (Velopack writes there even when `LOCALAPPDATA` is set to a test folder).
  - `Shell/StartupToolsCheckE2ETests` opens the built app three times on a hidden desktop, with its own
    data folder and the engine's capture, camera, sound-device and graphics-encoder plugins stubbed. A
    copy opened while Stream Studio is open must close without touching the tools, and a copy opened
    while it's closing must wait until it has finished closing before it checks them. It takes about
    20 seconds and needs the three zips and a Release build of the app.
  - `Shell/NewWindowGuardE2ETests` opens the built app on a hidden desktop and tries every way a page
    can open a window to a link the app refuses: a form that targets a new window, a link or
    `window.open` inside a frame, another window's `open()`, and Ctrl-click or middle-click on a link in
    a frame. It makes up a link type (`ssprobe-...`, for the current user only, removed at the end)
    whose handler writes each address it is given to a file, first checks that Windows really runs it,
    and fails if any try reaches it. It also checks that the page and every frame in it come with the
    sandbox (`PageSandbox`), that Enter in a form still sends it, and that the app's log shows
    BlazorWebView's own new-window handler was taken off. It takes about 30 seconds and needs the three
    zips and the app built in the same configuration as the tests (or `STREAMSTUDIO_TEST_APP_DIR`).
  - `Engine/ObsReimportDryRunTests` and the Streamlabs dry run only run when `STREAMSTUDIO_DRYRUN_OBS_DIR`
    or `STREAMSTUDIO_DRYRUN_SLOBS_DIR` points at a copy of real OBS or Streamlabs settings. They print
    only counts and source types.
- The 0.5 layout editor tests are opt-in the same way and use the same ports. They need the three zips
  and the app built in the same configuration as the tests (or `STREAMSTUDIO_TEST_APP_DIR`):
  - `Shell/LayoutEditorE2ETests` uses the mouse and the keyboard on the built app with the built-in
    engine: dragging, snapping to the middle with its guide, Ctrl to drag without snapping, arrow-key
    nudges, Ctrl+Z and Ctrl+Y, Ctrl+click to select two things and lining them up, and TikTok's own
    picture (drag, undo, redo, hide, show and **Match Twitch**). It then runs the same editor against
    `FakeObsServer` acting as OBS 29.1.3 (websocket 5.2.3) and OBS 32.2.2 (5.7.4), with front-to-back
    order and the TikTok area. It logs how smoothly the editor drew each drag (frame times). It takes
    about a minute.
  - Two measurements also need `STREAMSTUDIO_PERF=1` (and add their numbers to `STREAMSTUDIO_PERF_OUT`).
    Neither starts while anyone on the PC is live (an NVENC session, a connection to port 1935, or OBS,
    Streamlabs, Stream Studio, ffmpeg or MediaMTX running):
    - `Engine/LayoutEditorPerfTests.EditingWhileLiveDropsNoFrames` goes live with the built-in engine to
      MediaMTX on `127.0.0.1` (Twitch 1920x1080 at 60 fps and 6000 kbps on NVENC, plus TikTok's own
      720x1280 picture at 30 fps and 3000 kbps), with the live picture showing. It sits still, then
      moves three things on Twitch's picture and then two on TikTok's picture 60 times a second, for
      20 seconds each. It fails if the engine drops below 58 fps, if a single Twitch frame is lagged,
      skipped or dropped, or if a move fails. It stops if someone goes live. It takes about 90 seconds.
    - `LayoutEditorE2ETests.MeasuresDragSmoothnessAt1440p` opens the app maximized on a 2560x1440 screen
      (or makes the page that size) with the engine at 60 fps. It sits still for 10 seconds, then drags
      the logo around a circle three times, and reports the page's frame times, how often it told .NET,
      the live picture's frame rate and the CPU and GPU use. It takes about 35 seconds.
    - On a test PC in 0.5.0 (a 2560x1440 screen at 150 %), both
      passed. Live, the engine kept 60 fps, with no lagged, skipped or dropped frames while still or while
      things moved, and used about 1 % of the PC. In the app, dragging drew every frame 16.7–16.8 ms apart
      (60 fps), told .NET about 8 times a second, and used about 4 % of the PC (2.5 % sitting still). The
      GPU readings are for the whole card: it idles at about 17 % in its lowest power state.
  - `Shell/ScreenshotTourTests` takes the pull request's pictures at 1280x800 and 1920x1080 with
    made-up OBS and Streamlabs files: the Studio, the layout editor (one thing selected, the exact
    numbers, two things selected, the right-click menu and TikTok's picture), Effects, adding a game
    and a camera, Settings, bringing things over and Welcome. Set `STREAMSTUDIO_SHOTS_DIR` to keep them.
- The 0.6 chat tests never connect to Twitch. `FakeTwitchChatServer` (`tests/StreamStudio.IntegrationTests/Chat`)
  stands in for Twitch chat on `127.0.0.1:19800-19899` and sends made-up messages, deletions, timeouts
  and clears. These tests are opt-in with `STREAMSTUDIO_INTEGRATION=1`:
  - `Overlay/OverlayPlaywrightTests.TwitchChatFromALocalStandInShowsWithItsLogoAndRemovalsApply` checks
    in Edge that nothing connects until something shows chat, that chat is read anonymously and nothing
    is ever sent, that each message shows with the Twitch logo (named "Twitch" for screen readers), its
    badges, colour and emotes, that the logo can be turned off, that a deleted message, a timeout and a
    cleared chat remove messages, and that turning the chat box off closes the connection.
  - `Shell/ChatPanelE2ETests` opens the built app (it needs the three zips and a Release build, like the
    0.5 tests) with TikTok and YouTube turned on, and checks the chat on the Studio page: the notes for
    TikTok and YouTube, setting up the channel, messages with the Twitch logo, badges and name colours
    (and that a screen reader hears each message's parts as separate words), holding still while
    scrolled up with **3 new messages**, the keyboard, a moderator's removal, folding it away, a small
    window, the Go Live rows about chat on TikTok, one shared connection, and that the connection closes
    once nothing shows chat. It also checks that no page says "Something went wrong", even when it's left
    straight away. It takes about a minute and a half. The test copy of the app is pointed at the stand-in
    with `STREAMSTUDIO_TEST_TWITCH_CHAT_URL`, which only works in a copy with its own data folder
    (`STREAMSTUDIO_DATA_ROOT`) and only for a `ws://` address at a loopback IP such as `127.0.0.1`.
  - `Engine/TikTokChatMaskIntegrationTests` also needs `STREAMSTUDIO_TEST_OBS_ZIP`. It starts the real
    engine with a red web page standing in for the overlay, and checks pixel by pixel that TikTok's
    picture leaves out the chat box's area (in the middle, moved, turned, and in a scene shown inside
    another scene), that **Also show on TikTok** brings it back, and that the Twitch picture doesn't
    change. It takes about 15 seconds, and doesn't start while anyone on the PC is live (an NVENC
    session or a connection to port 1935).
- The 0.7 measurement, `Engine/LayoutEditorPerfTests.SharpAndSmoothDropsNoFrames`, is opt-in like the
  0.5 measurements (`STREAMSTUDIO_INTEGRATION=1`, `STREAMSTUDIO_PERF=1` and the OBS and MediaMTX zips)
  and doesn't start while anyone on the PC is live. It goes live the same way with **Sharp and smooth**
  (Twitch 1920x1080 at 60 fps and 6000 kbps on NVENC) and TikTok's Best picture (1080x1920 at up to
  60 fps and 6000 kbps). It also fails if, from going live to stopping, TikTok's stream lagged or dropped
  a frame or an encoder fell behind (read from the engine's log). Both live measurements also report
  how busy the graphics card's video encoder was. On a test PC in 0.7.0, run on
  `127.0.0.1:19900-19999` (`STREAMSTUDIO_TEST_PORT_BASE=19900`), both passed with 2 encoding sessions,
  60 fps and no lagged, skipped or dropped frames on either stream:
  - Sharp and smooth with TikTok's Best picture: the engine used 1.6–2.0 % of the PC (0.25–0.31 of a
    core), the GPU 16 % and its video encoder 64–65 %. Twitch's test server got 6076–6086 kbps and
    TikTok's 6076–6079 kbps; TikTok's stream sent 60 frames a second.
  - 0.5.0's test (TikTok's 720x1280 picture at 30 fps): the engine used 1.1 % of the PC (0.17–0.18 of
    a core), the GPU 19–21 % and its video encoder 57–58 %.
- `Shell/StreamQualityE2ETests` (0.7, opt-in with `STREAMSTUDIO_INTEGRATION=1` and the three zips, like
  `Shell/ChatPanelE2ETests`) opens the built app's Settings with the built-in engine and checks
  **Stream quality**. With the graphics card making the video (the engine's default when it finds one),
  **Sharp and smooth** is marked **Best fit**, its list says only the frame rate changes (30 → 60),
  **Cancel** changes nothing, **Apply** makes the engine send 1920x1080 at 60 fps and 6000 kbps, and
  **Recommended** puts it back to 30. With the processor (x264), it says **Your PC may not keep up**, the
  box that asks before changing adds a plain caution, the caution stays shown while it's in use, and
  **Smooth motion** clears it. It never goes live, takes about 45 seconds and doesn't start while anyone
  on the PC is live. Set `STREAMSTUDIO_SHOTS_DIR` to keep its pictures.
- `Shell/SceneSwitcherE2ETests` (opt-in with `STREAMSTUDIO_INTEGRATION=1` and the three zips, like
  `Shell/ChatPanelE2ETests`) tests off-air editing, scene groups, and switching a scene on and off on
  Studio and Go Live. It never goes live and takes about 40 seconds.
- **Secure connections to the platforms (0.8).** The relay's FFmpeg (gyan.dev's 9.0.2 essentials build)
  makes its secure connections with GnuTLS. For an `rtmps://` platform address, `FfmpegArgs` adds
  `-tls_verify 1`, and right before each start the destination adds `-ca_file` with `trusted-roots.pem`
  in `%LOCALAPPDATA%\StreamStudioData\runtime`. `WindowsTrustedRootsFile` rebuilds that file for each
  start (so it includes a root Windows has just fetched) from the roots Windows trusts for websites
  (current user and local machine, without distrusted, expired or not-for-websites ones). It never comes
  with the app, so it can't go stale. Without `-ca_file`, GnuTLS would read Windows' store itself, but it
  would then also trust the intermediate store and ignore Windows' distrusted list and usage limits
  (GnuTLS's `lib/system/certs.c`), so every `rtmps://` output gets `-ca_file`, and FFmpeg isn't started
  for that destination when it can't have one: when Windows lists no roots for websites, when Windows'
  list can't be read or the file can't be written (an older file isn't used either), or when the file's
  path can't be given to FFmpeg (see below). The destination then waits and tries again, and Go Live says
  so (`RelayErrorMapper.TrustedListUnavailable`). GnuTLS opens the file with the ANSI functions, so when
  its path isn't ASCII (some Windows user names), FFmpeg gets the bare file name, relative to its working
  folder (the same runtime folder), and isn't started when that isn't possible
  (`FfmpegArgs.TrustedRootsArgument`). Right before FFmpeg starts, `WindowsSecureConnectionCheck` makes a
  secure connection with .NET's `SslStream` and Windows' own checks (which can fetch a missing root),
  then closes it without sending anything. When Windows refuses the certificate, FFmpeg isn't started
  and Go Live says what to try; when the check can't finish, FFmpeg still checks for itself.
  `-tls_verify` and `-ca_file` are never added for the relay's own `rtmp://127.0.0.1` input or for
  `rtmp://` targets, and nothing falls back to `rtmp://`. `DestinationUrl.Build` refuses an `rtmps://`
  address with a user name or password in it (an `@` between `rtmps://` and the next `/` or `?`, where
  FFmpeg's `av_url_split` looks for them) with `DestinationUrl.NameAndPasswordWarning`: with them,
  FFmpeg's RTMP sign-in (Adobe or Limelight, `rtmpproto.c`) connects again after `av_opt_set_dict` has
  used up `-ca_file` and `-tls_verify`, so that connection wouldn't be checked against the list.
  `DestinationStatus.Secure` says whether the running FFmpeg sends securely: after a switch to a secure
  server while live, Go Live keeps warning (`DestinationUrl.StillNotSecureWarning`) until **Apply now**
  restarts that destination. Twitch's and YouTube's defaults are their official secure addresses
  ([Twitch's ingest list](https://ingest.twitch.tv/ingests),
  [YouTube Help](https://support.google.com/youtube/answer/10364924)). `SettingsService` moves servers
  that are still exactly the old `rtmp://` defaults once (`SecureServersApplied`).
- **Who may send to the relay (0.8).** `MediaMtxConfig` only lets `127.0.0.1` and `::1` publish to
  `live` and `vertical`. With **Allow OBS on another PC** (own OBS only), MediaMTX listens on `0.0.0.0`,
  `live` also takes her other PC's addresses (`LanIngest`: the OBS host Stream Studio controls, plus the
  name or address in `Relay.LanPublisherAddress`, looked up again every 30 seconds) and has
  `overridePublisher: false`, so nobody can push off a picture that's arriving. Only IPv4 addresses are
  let in (IPv4-mapped ones are converted): on `0.0.0.0`, MediaMTX's RTMP server only listens on IPv4
  (`internal/restrictnetwork/restrict_network.go` in MediaMTX 1.21.1), so Settings asks for an address
  like 192.168.1.20 instead of an IPv6 one. When the addresses change while the relay runs,
  `RelayEngine` rewrites the config and also sends the new `authInternalUsers` through MediaMTX's
  control API on `127.0.0.1` (`MediaMtxApi.SetUsersAsync`, `PATCH /v3/config/global/patch`), because
  MediaMTX's file watcher ignores a change that comes within a second of the previous one
  (`internal/confwatcher`, `minInterval`). A change to the users only reloads them, without restarting
  listeners or paths, so a picture that's arriving keeps going. Until MediaMTX takes the new list,
  Settings keeps showing the old one, and it's sent again 5 seconds later. On this PC only, `live`
  keeps MediaMTX's default (a reconnecting sender replaces its own stalled connection at once).
  `vertical`, the reader and the API stay on this PC. `ObsWebSocketClient` never sends
  `GetStreamServiceSettings` to OBS on another computer, alone or in a batch. OBS counts as on this PC
  (`ObsProcessManager.IsLocalHost`) only when its host, read with `System.Uri` as `ConnectAsync` reads
  it, is exactly `localhost` or a loopback IP: any user info (`127.0.0.1@example.com` connects to
  example.com), port, path, query or fragment makes it another computer, so every rule for one applies.
  Browser sources' settings (like Streamlabs widget links, with their tokens) still cross that `ws://`
  connection (`GetInputSettings`, `CreateInput`, `SetInputSettings`, and the `InputCreated` and
  `InputSettingsChanged` events), and Settings says so next to **Allow OBS on another PC**.
- The 0.8 security tests (`Relay/RelaySecurityIntegrationTests`) are opt-in with
  `STREAMSTUDIO_INTEGRATION=1` and need `STREAMSTUDIO_TEST_MEDIAMTX`, `STREAMSTUDIO_TEST_FFMPEG` and
  `STREAMSTUDIO_TEST_FFPROBE`. They run MediaMTX on `127.0.0.1` (from the same port block as the other
  tests) as a secure test server, with certificates made for the test and saved as files in its
  temporary folder. Those are trusted only through FFmpeg's `-ca_file` and a custom trust list in .NET,
  never added to Windows' certificate stores, and nothing connects to a real platform. They check that
  FFmpeg and Windows' check refuse a server Windows doesn't trust, one signed by another authority, one
  for another name and an expired one, and that the test server never sees those keys. They check that
  only allowed addresses can send (her other PC is played by `127.0.0.3`, someone else's by
  `127.0.0.2`), that a second sender is turned away, that a new one takes over after the first stops
  (about 2 seconds) or stalls (about 10 seconds, MediaMTX's `readTimeout`; on this PC only, about 2
  seconds), and that TikTok's own picture only comes from this PC. They check that a new address for her
  other PC (`127.0.0.4`), sent through the control API, is let in without touching the config file,
  while the picture that's arriving keeps going, and that the old address is then turned away. Finally,
  the relay goes live to the secure test server, reconnects after it restarts and after FFmpeg is
  killed, and never starts FFmpeg for a server Windows refuses. They take about 2 minutes.
- **The chat window over a game (0.9).** `GameChatWindow` is a plain WPF window, not a web view (a
  WebView2 doesn't draw inside a window with `AllowsTransparency`). It's a layered window
  (`AllowsTransparency`, drawn with `UpdateLayeredWindow`), so the see-through background is per pixel.
  `ChatWindowNative.WantedExStyle` gives it `WS_EX_TOOLWINDOW` (not in Alt+Tab or on the taskbar) and
  `WS_EX_NOACTIVATE`, takes away `WS_EX_APPWINDOW`, and adds `WS_EX_TRANSPARENT` while it's locked, so
  clicks and the mouse wheel go to the window underneath. It never becomes the active window, so the game
  keeps the keyboard: it's shown with `ShowActivated="False"`, `WM_MOUSEACTIVATE` answers
  `MA_NOACTIVATE`, every `WM_WINDOWPOSCHANGING` gets `SWP_NOACTIVATE`, `WM_STYLECHANGING` keeps its
  extended style, and a `WM_ACTIVATE` would be logged as a warning. Windows' own move and resize loop
  would activate it, so it moves itself: while the mouse button is down after a press on it, it follows
  `GetCursorPos` every 15 ms (no timer runs otherwise). Its spot is kept in screen pixels
  (`ChatWindow.Placement`) and set with `SetWindowPos`. `WindowPlacementMath.ChatWindow` puts it back
  fully on the screen most of it was on, or at its default spot on the main screen (380x520 at that
  screen's scaling, near the right edge, halfway down) when that screen is gone. `ChatWindowController`
  (Core) holds one `IChatFeed.Watch()` lease while it's open, reopens it at start when `ChatWindow.Open`
  was left true (`RestoreAtStart`), and leaves `Open` true when Stream Studio quits (`CloseForQuit`).
  `ChatWindowFeed` redraws through `ChatRedraw` (at most every 250 ms), and `ChatWindowMessages` has the
  rules: Twitch only, the newest 100, nothing fades, scrolled back holds still, removals go at once, and
  locking goes back to the newest. Messages are `Run`s in a `TextBlock` (badges and emotes are
  `InlineUIContainer`s): nothing is parsed as XAML or turned into a link, and no message text is logged.
  `EmoteImages` fetches emote pictures with `EmoteImagePolicy`: only from
  `https://static-cdn.jtvnw.net/emoticons/v2/` (that exact host, its default port, no user info, query
  or fragment), always the `static` PNG (the first frame), with redirects off and the final address
  checked again, no cookies, image content types only, at most 512 KB and 256x256 pixels (read from the
  PNG's header before it's unpacked), 4 at a time, at most 32 waiting or loading (past that, a new emote
  shows its words and is asked for again when its line is next drawn), 5 seconds each counted from when
  it's asked for (waiting for a turn included), and 300 kept in memory. One that can't load or doesn't
  arrive in time shows the emote's words, and is tried again after 5 minutes. `HotkeySettings.ChatWindow`
  ("Ctrl+Alt+KeyC") is the only app-wide shortcut that has a default: `SettingsService` adds it once to
  older settings files (`ChatWindowShortcutApplied`), unless another shortcut already uses Ctrl+Alt+C, so
  a cleared shortcut stays cleared. It's only registered while the window is open:
  `HotkeyBindingMapper.CreateBindings(..., chatWindowOpen)` adds it last, and `HotkeyCoordinator` applies
  the bindings again when the window opens or closes. `WpfHotkeyService` registers only what changed
  (`HotkeyRegistrationPlan`), so opening or closing the window never lets go of her other shortcuts, even
  for a moment. While it's closed, the shortcut's action (`ChatWindowController.ToggleLock`) does nothing.
  When the open window's shortcut can't be registered, `ChatShortcutWatch` has `HotkeyCoordinator` show a
  tray balloon once each time the window opens (`ChatWindowPresenter.ShortcutProblem`, at most 255
  characters, cut in the problem part, never in the way out), and the toolbar's hint
  (`ChatWindowPresenter.LockHint`) says to unlock it from the tray or the chat in Studio, which both have a
  Lock/Unlock button while it's open, as does the **Chat overlay** page. `User32.KeepOutOfCaptures` asks Windows for
  `WDA_EXCLUDEFROMCAPTURE` once the window has a handle, again after it's shown if that didn't take, and
  reads the answer back with `GetWindowDisplayAffinity`; only a read-back of `0x11` counts as left out.
  On Windows older than 10 version 2004 (which Stream Studio doesn't support) captures would show an
  empty box instead, so there it doesn't ask.
  When the window isn't left out, `ChatWindowOnStream` (Core) works out whether a scene shows it. It looks
  when the window opens, closes or moves to another screen, when the list of display captures that might
  show it changes, and when a page with the note opens. A display capture (`ObsSourceKind.Screen`) might
  show it when it's turned on in a scene, when it isn't in any scene's list (so it may be inside a group,
  whose insides aren't listed), or, while any group is turned on, always. One that might show it counts as
  showing the window when its `monitor_id` is the window's screen (OBS 32 matches the screen's device
  path, then its `\\.\DISPLAYn` name), is blank, or can't be read: OBS answers with an error other than
  "not found", or doesn't answer within 5 seconds. `DUMMY` (no screen picked) doesn't count, and neither
  does one OBS says it can't find. Only the engine or OBS Stream Studio is connected to is looked at, and a
  display capture switched to another screen is only noticed at the next of those moments. The tests are `Chat/ChatWindowControllerTests`,
  `Chat/ChatWindowOnStreamTests`, `Chat/ChatShortcutWatchTests`, `Chat/EmoteImagesTests`,
  `Hotkeys/HotkeyRegistrationPlanTests`, `Presentation/Chat/ChatWindowFeedTests`,
  `Presentation/Chat/ChatWindowMessagesTests`,
  `Presentation/Chat/ChatWindowPresenterTests`, `Settings/ChatWindowSettingsTests` and
  `Shell/ChatWindowPlacementTests`. `Shell/ChatWindowE2ETests` (opt-in with `STREAMSTUDIO_INTEGRATION=1`
  and the three zips, like `Shell/ChatPanelE2ETests`, with the same stand-in for Twitch chat) opens the
  built app on a hidden desktop with Ctrl+Alt+C turned off. It pops the window out from the Studio page and
  the Chat page and checks how it's set up (on top, never the active window, not in Alt+Tab or on the
  taskbar, see-through, and clicks going through only while it's locked), that the **Lock chat window** and
  **Unlock chat window** buttons on both pages lock and unlock it, the tip about closing Stream
  Studio, that chat keeps coming over one connection while the panel is folded and another page is open,
  that the connection closes after the window does, and that no message reaches the log. A second test
  starts the app with the window left open and locked, half off the main screen, and checks that it opens
  again fully on that screen, locked, with clicks going through, and is still remembered as open after
  Stream Studio quits. They take about 4 minutes.
- **The pop-out soundboard (0.10).** `GameSoundboardWindow` is a plain WPF window like `GameChatWindow`, and
  shares its base, `OverlayGameWindow`, to stay out of the game's way: `WS_EX_TOOLWINDOW` and
  `WS_EX_NOACTIVATE` without `WS_EX_APPWINDOW`, `ShowActivated="False"`, `MA_NOACTIVATE`, `SWP_NOACTIVATE` on
  every `WM_WINDOWPOSCHANGING`, its extended style kept on `WM_STYLECHANGING`, and a `WM_ACTIVATE` logged as
  a warning. She clicks it, so it never gets `WS_EX_TRANSPARENT` and has no lock. Nothing on it can take
  focus (`Focusable="False"`, `IsTabStop="False"`). It moves and resizes itself while the mouse button is
  down after a press on it (following `GetCursorPos` every 15 ms, only then), and when a move takes it onto a
  screen with other scaling, it's resized for that screen straight away and put back under the mouse, as the
  chat window is since 0.9. `User32.KeepOutOfCaptures` leaves it out of screen captures
  (`WDA_EXCLUDEFROMCAPTURE`, read back). `WindowPlacementMath.SoundboardWindow` puts it back fully on the
  screen most of it was on, or at its default spot (360x320 at the main screen's scaling, near the left
  edge, halfway down, away from the chat window's) when it was never moved or that screen is gone.
  `SoundboardWindowController` (Core) opens and closes it from the Soundboard page's **Pop out** button and
  the tray, reopens it at start when `SoundboardWindow.Open` was left true, and leaves `Open` true when
  Stream Studio quits. The window remembers its spot and board (`SoundboardWindowSettings`): `SettingsService`
  drops a spot or size that isn't a number on a real desktop and a board id that can't be one, and a board
  that's been deleted shows her first one. `SoundboardWindowModel` works out what to show only when her
  sounds, keys or sound recorder change, and the window redraws only when the result is different.
  The model's `ISoundRecorder` opens **Record a sound** and imports what is saved through `IMediaLibrary`.
  WPF drag-and-drop sends the same `StudioActions.MoveSound` and `SoundboardGroups.Move` operations used
  by the Blazor Soundboard page, so membership and order stay identical and one Undo restores either.
  `SoundGroup.ParentId` stores nested groups; the flat `Soundboard.Groups` list still stores each sibling's order.
  `StudioState.SoundTagGroups` stores the global parent groups while each `SoundItem.Tags` keeps its own
  `SoundTag` objects. `SoundTags` normalizes and matches both; the main page, shared Blazor pickers and
  `SoundboardWindowModel` use the same any-selected-tag rule and keep each filter in memory only.
  Its timers are the window drag's,
  the 350 ms "playing" light after a click, and a once-a-second countdown while she's testing her keys.
  A click calls `IStudioEvents.PlaySound`, the same as the Soundboard page, so **On stream** and **Only me**
  still apply. Sound names are `TextBlock` text and never logged.
- **Sound keys only while she's live or testing them (0.10).** A sound's key (`SoundItem.Hotkey`) is only
  registered while `ISoundKeys.State.On`: while she's live (`ObsStatus.Streaming`, or the relay is live: the
  same test as the go-live shortcut), for a minute after the stream stops (`SoundKeys.ReconnectGrace`, so a
  reconnect doesn't let go of them), and while she tests them (`StartTest`, for `SoundKeys.TestLength`, 10
  minutes). A test is never saved, so it's off when Stream Studio starts, and going live ends it.
  `HotkeyBindingMapper.CreateBindings(..., soundKeysOn)` still makes sounds' bindings while they're off, marked
  `Standby`, so `MarkDuplicates` catches clashes all the time and the same shortcut wins a clash either way;
  `HotkeyRegistrationPlan` and `WpfHotkeyService` let go of them (`HotkeyPlanAction.Standby`) without touching
  her other shortcuts, which stay registered all the time. `HotkeyCoordinator` applies the bindings again on
  `ISoundKeys.Changed`, ignores a sound's key pressed just after they switched off, and logs that a sound
  key played without saying which. When some can't be registered as they switch on, `SoundKeysWatch` has it
  show one tray balloon (`SoundKeysPresenter.KeysProblem`), and the log only says how many.
  `HotkeyStatusKind.Standby` shows as `HotkeyBindingMapper.StandbyMessage` ("Works while you're live, or
  while you test your keys."), not as a problem. `SoundKeysPresenter` has the status words for the
  Soundboard page and the pop-out, and `KeyWarning`, which the sound editor's recorder (`HotkeyRecorder`
  with `SoundKey`) shows for a key without Ctrl, Alt, Shift or Win. The tests are
  `Hotkeys/SoundKeyBindingsTests`, `Hotkeys/SoundKeysTests`, `Hotkeys/SoundKeysWatchTests`,
  `Presentation/Sounds/SoundKeysPresenterTests`, `Presentation/Sounds/SoundboardWindowPresenterTests`,
  `Presentation/Shortcuts/ShortcutsPresenterTests`, `Settings/SoundboardWindowSettingsTests`,
  `Shell/SoundboardWindowPlacementTests`, `Sounds/SoundboardWindowControllerTests` and
  `Sounds/SoundboardWindowModelTests`. `Shell/SoundboardWindowE2ETests` (opt-in, like
  `Shell/ChatWindowE2ETests`) opens the built app on a hidden desktop with silent sounds at volume 0 that
  only play in the app, where the page's player is stood in for. It checks a click on the Soundboard page;
  that the Soundboard and Shortcuts pages say the sound's key waits for her to go live or test; popping the
  window out and closing it from the Soundboard page; how it's set up (on top, never the active window, not
  in Alt+Tab or on the taskbar, and taking clicks); its default spot; that it's left out of screen captures
  when Windows allows that on the hidden desktop; moving it onto a screen with other scaling and back; how
  much processor time Stream Studio uses idle with it open (logged, not checked); that it's
  only drawn when something changed; and that no sound name reaches the log. A second test starts the app
  with the window left open, half off the main screen, on a board that's been deleted, and checks that it
  opens again fully on that screen and is still remembered as open after Stream Studio quits. Global
  shortcuts are shared with the real desktop, so they never go live or press **Test keys**. Each test's
  copy of Stream Studio is ended, and the test fails, if it's still running 58 seconds after it started
  (`AppTimeLimit` in `StudioAppTestBase`, off for the other tests). They take about 3 minutes.
- **Viewer count and stream title (0.11).** The pages only know `IChannelPlatform` (`Platforms/ChannelPlatform.cs`:
  a `ChannelStatus` with the connection and `ViewerCount`, `Changed`, `ReadTitleAsync` and `UpdateTitleAsync`),
  so Twitch and Kick are registered in `PlatformRegistration` without changing the pages.
  Twitch goes through `TwitchApi`, to `https://id.twitch.tv` and
  `https://api.twitch.tv` only, with Twitch's documented requests and nothing unofficial: its own
  `SocketsHttpHandler` (no redirects, cookies or decompression, 64 KB of headers), 15 seconds per request
  connection included, answers over 64 KB ignored, and Twitch's `Ratelimit-*` headers read.
  `TwitchApiOptions.ForEnvironment` points it at `STREAMSTUDIO_TEST_TWITCH_API_URL` only with a test data root
  and only for an `http://` loopback address, as `TwitchChatOptions` does for chat. `TwitchAccount` signs in
  with Twitch's Device Code Grant Flow for a public client, with Stream Studio's own Client ID
  (`TwitchClientId.BuiltIn`) or one pasted from an app of the user's own (`TwitchClientId.Normalize` checks
  its shape before anything is sent) and no client secret, port or local
  server. It asks for one scope, `channel:manage:broadcast`, polls at Twitch's interval (kept between 1 and 60
  seconds, 5 seconds more on `slow_down`) until the code runs out (kept between a minute and an hour), and
  handles `authorization_pending`, denied and expired codes. It saves her login and user ID from
  `/oauth2/validate` (`TwitchAccountSettings`), keeps the tokens in `secrets.dat` (`twitch-access-token`,
  `twitch-refresh-token`) registered with `ISecretMasker`, validates them at start and every hour, saves the
  new one-time refresh token every time it refreshes, retries a request once after a 401 and a refresh, and
  shows **Connect Twitch again** (`ChannelConnection.NeedsReconnect`) when a refresh fails. Disconnecting
  revokes the token (`/oauth2/revoke`) and deletes it. Nothing is sent before she connects or after she
  disconnects. `TwitchChannel` reads her viewer count (`GET /helix/streams`) only while
  `ISoundKeys.State` is `Live` or `InGrace` (never `Testing`): every 60 seconds (`PollEvery`), every 30 while it
  says **Starting…** (`PollWhileStarting`, for the first 5 minutes), doubling after errors up to 5 minutes
  (`MaxWait`), shown as unavailable after 3 failures, and waiting for `Ratelimit-Reset` after a 429 or when
  none are left. It reads and changes the title (`GET` and `PATCH /helix/channels`, the `PATCH` with only
  `title`), then reads it back. `TitleText.Clean` makes a title plain text on one line, and Twitch takes 140
  characters (`TitleText.TwitchMaxLength`), counted in UTF-16 units like the title box's `maxlength`, which
  is never more than Twitch counts. Every word on the pages is in `Presentation/Platforms/ChannelWords`.
  The pages are `TwitchConnect` (`/twitch`), and in `Components/Platforms` `ViewerCountLine` (Go Live),
  `NavViewerCount` (the sidebar), `StreamTitleCard` and `StreamTitleBox`. `WpfChatWindowHost` hands the
  chat window's words to `GameChatWindow.SetViewers` only when they change, and the window shows them in its
  header only while it's left out of captures. The host logs when they start or stop showing, never the
  number. The tests are
  `Platforms/TwitchAccountTests`, `Platforms/TwitchApiTests`, `Platforms/TwitchChannelTests` and
  `Platforms/ChannelWordsTests`, against `Platforms/TwitchFakes`, a stand-in that turns down any request whose
  method, fields or headers aren't what Twitch's docs say (Helix needs both `Client-Id` and `Authorization:
  Bearer`), and checks that no token, device code or Client ID reaches a log. `Shell/TwitchE2ETests` (opt-in,
  like `Shell/ChatWindowE2ETests`) runs the built app on a hidden desktop against
  `Platforms/FakeTwitchApiServer`, an equally strict stand-in on `127.0.0.1:19700-19799`: it connects with
  a code through Stream Studio's own app (nothing to paste), and again through an app of its own whose
  Client ID it pastes under **Advanced**, reads and changes the title, and goes live (to an address on
  `127.0.0.1`, never Twitch) to see the
  viewer count on Go Live, in the sidebar and in the chat window. It never clicks the buttons that open a
  browser.
- **Alerts (0.12).** `StudioState.Alerts` (`AlertSettings`, one `AlertRule` per `AlertKind`) is checked by
  `StudioService.NormalizeAlerts` (every kind once, numbers clamped, words on one line, only valid media ids),
  and `MediaReferences` keeps alert sounds and pictures, also when a page deletes a file straight away
  (`StageEditorMath.IsMediaReferenced` asks it too). `Alerts/AlertCatalog` has each kind's EventSub type
  and version, the scope it needs, its default words and its minimum. `TwitchAccount` asks for
  `channel:manage:broadcast` plus what `ITwitchScopeNeeds` (`AlertScopeNeeds`: the kinds that are on, only
  while alerts are on, plus `channel:read:redemptions` and `channel:manage:redemptions` when sound rewards
  are enabled) says, keeps the scopes `/oauth2/validate` returns (`ITwitchAccount.Scopes`), and while
  connected `StartConnect` runs a second device-code sign-in (`TwitchAccountStatus.Approving`): the old one
  keeps working until the new one is approved, and cancel, decline, expiry or a code approved on another
  Twitch account (`TwitchConnectProblem.DifferentAccount`) leave it as it was; the hourly check changes
  `Scopes` only while the sign-in it checked is still the current one.
  `TwitchEventSub` is the WebSocket client for `wss://eventsub.wss.twitch.tv/ws` (only `ClientWebSocket`, no
  new package): it waits 10 seconds for `session_welcome`, has the listener subscribe on its own task,
  treats keepalive plus 5 seconds of quiet as lost, follows `session_reconnect` only to `wss://` on
  `twitch.tv` (keeping the old socket until the new welcome, without subscribing again), drops repeated
  `message_id`s, backs off from 1 second to a minute (reset after a minute connected), and sends nothing:
  `KeepAliveInterval` is zero and .NET answers Twitch's pings. `TwitchEventSubOptions.ForEnvironment` points
  it at `STREAMSTUDIO_TEST_TWITCH_EVENTSUB_URL` only with a test data root and only for a `ws://` loopback
  address. `TwitchAlerts` listens only while alerts are on, Twitch is connected, the scopes are known and she
  is live with Twitch turned on (`ISoundKeys` `Live` or `InGrace`, like the viewer count) or
  `ListenWhenNotLive` is on; it subscribes the kinds that are on and approved
  (`POST /helix/eventsub/subscriptions`, `TwitchApi.SubscribeEventAsync`; it keeps the subscription id Twitch
  returns), subscribes newly turned-on kinds on the same session, and deletes a turned-off kind's
  subscription (`DELETE /helix/eventsub/subscriptions?id=`, `TwitchApi.DeleteEventSubscriptionAsync`; a 404
  counts as gone) so Twitch stops sending it at once. When the delete doesn't work (after the same three
  tries as a subscribe) or the id isn't known (Twitch answered 409), the connection starts over with only
  the kinds that are on; a kind turned back on waits for its delete to finish. A kind Twitch refuses is
  asked again after a new sign-in or a change in the approved permissions (`TwitchAccount.SignIns` and the
  scopes), when it is turned off and on, or on a new connection, never in a loop; when Twitch refuses every
  kind it stops until her alerts or scopes change.
  `TwitchSoundRewards` creates rewards disabled and persists their audio mapping before enabling them.
  `AlertQueue` serializes reward audio with other alerts; `OverlayHub` requires one OBS client and waits
  for its playback acknowledgement before `TwitchAlerts` marks the redemption fulfilled. Missed or
  unconfirmed playback remains pending on Twitch.
  `TwitchEventSubParser` reads the frames and events (a `channel.subscribe` with `is_gift` is skipped: the
  gift's own event counts it; a message whose `payload` is missing or isn't an object is skipped, never
  thrown on). `AlertQueue` plays one alert at a time on an injected `TimeProvider`: her
  words filled in once by `AlertText.Fill` (strangers' text cleaned by `AlertText.Clean`), the gap, skip,
  pause, clear, at most 30 waiting and 15 follows a minute, and the last 20 in memory for Recent alerts. A
  test or a replay goes ahead of the real alerts waiting (the oldest first, after the alert on stream and its
  gap) and still plays while paused. `OverlayHub.ShowAlert` sends `{type:"alert"}` to the overlay page and
  preview and routes the sound like a soundboard sound, under the alert's id; `EndAlert(id, stopSound)` takes
  the popup off and, with `stopSound`, the sound too. The queue always asks for it, when an alert's time is
  up and when she skips it, so a sound longer than the alert's seconds can't play into the gap or over the
  next alert. The page script draws it with `textContent` only (`alerts.view` checks every
  field). Words are in `Presentation/Alerts/AlertsWords`, the page is `Components/Pages/Alerts.razor`
  (`/alerts`). Tests: `Alerts/AlertBasicsTests`, `Alerts/AlertQueueTests`, `Platforms/TwitchEventSubParserTests`,
  `Platforms/TwitchEventSubTests` (against `Platforms/FakeEventSubServer`, a stand-in on `127.0.0.1` that
  scripts welcomes, keepalives, moves, revocations, close codes and pings, and counts anything the client
  sends), `Platforms/TwitchAlertsTests` and `Platforms/TwitchAccountAlertsTests` (with `TwitchFakes`, which
  now checks EventSub subscriptions and deletes against Twitch's docs and refuses a type without its scope),
  `Presentation/AlertsWordsTests`, `Overlay.Tests/OverlayAlertTests` and `Overlay/overlay-alert.test.mjs`.
  `Shell/AlertsE2ETests` (opt-in, like `Shell/TwitchE2ETests`) runs the built app on a hidden desktop against
  `Platforms/FakeTwitchApiServer` (which also takes EventSub subscriptions, checked like `TwitchFakes`, and
  grants the scopes a test sets in `AskedScopes`) and `Platforms/FakeTwitchEventSubServer`, a stand-in for the
  EventSub WebSocket in the same `127.0.0.1:19700-19799`. It sends a test alert to the stream overlay without
  Twitch; connected with only the title's scope, it sees raids subscribed and the rest asked for, approves
  the rest while she stays connected, sees every kind that's on subscribed on the same session, plays a
  follow once (the same `message_id` again is skipped), and stops listening when she disconnects. The alert
  sound is silent and the page's player is stood in for.
- Recorder (0.13): `DropZone` has an opt-in `Recordable` parameter. Where it's set, which is every place a sound
  is added (Soundboard add and replace, Alerts, Goals, Timers and Screens), **Record** sits next to **Browse**
  in `.ss-dropzone-actions`, calls `ISoundRecorder.RecordAsync` and hands the file it saved to the zone's
  `OnFiles`, the path a Browse pick takes, so each page imports it like any other file. The zone then calls
  `RecordedSound.Discard`, which deletes the temporary WAV and its folder, even when the import failed, and
  leaving the page cancels the recorder. `SoundRecorder` allows one window at a time (asking again brings it
  to the front and returns null), keeps the devices she chose in `AppSettings.Recorder`, deletes the sound files
  a crash left behind (older than a day) in `runtime\recordings` when it opens, and shows the window through `IRecorderWindowHost`
  (`WpfRecorderWindowHost` posts every call to the screen's thread, because WPF refuses to show or close a
  window while it's closing). `RecorderSession` is everything the window does apart from drawing it, with no
  WPF and no real devices: `RecorderPhase` (Ready, Recording, Review, Saving, Done), the question before a
  recording is thrown away, the trim, the name, the save and the clock (an injected `TimeProvider`). It
  reaches devices only through `IAudioDeviceCatalog`, `IAudioInputFactory` and `IAudioInput`, whose packets are
  stamped in 100 ns units. `AudioConverter` makes stereo decimals of what a device sends, `AudioResampler`
  brings them to 48 kHz, and `RecordingTimeline` puts each source's packets where they happened and mixes them
  (a source whose stamp jumps ahead of its sound by more than 0.1 s, or 10 ms when the device flags a glitch,
  is put back where it belongs, so a stall doesn't shift it). `TrimSuggestion` and `Waveform` (in
  `RecordingReview`) pick the quiet to cut and draw the picture, `WavFile` writes the 48 kHz stereo 16-bit file
  (it only turns a recording down, to a peak of 0.98, and never up) and `RecordingNames` cleans the name.
  `RecorderPresenter.View` turns a `RecorderState` into the `RecorderView` the window shows and holds every
  word on it. `NAudioAudioDevices` (NAudio.Wasapi 3.3.0, in the app only) opens a microphone, or a playback
  device's loopback for the speakers. Loopback packets come stamped ahead of the clock (about 160 ms on the PC
  it was measured on), and every second `DataAvailable` call hands over an empty buffer, which it skips.
  `RecorderWindow` is borderless and on top, is left out of screen captures the way the pop-out soundboard is,
  and answers `WM_MOUSEACTIVATE` with `MA_NOACTIVATE` while it waits and records, so a click never takes the
  keyboard from a game. `RecorderSourceRow`, `LevelMeter`, `WaveformControl` and `RecorderStyles.xaml` draw the
  rest, and `App.HideWindowForQuit` closes it without asking (`ISoundRecorder.CloseForQuit`). With
  `STREAMSTUDIO_TEST_FAKE_AUDIO=1` and a `STREAMSTUDIO_DATA_ROOT` (a test copy only), `FakeAudioDevices`
  stands in for the real ones: a microphone that plays 440 Hz, a second one that plays 660 Hz and speakers
  that play 880 Hz after a silent second, so a test can tell which was recorded; it says so in the log.
  Tests: `Core.Tests/Recording/`, `Core.Tests/Presentation/Recording/` and `Core.Tests/Settings/RecorderSettingsTests`.
  `Shell/RecorderE2ETests` (opt-in, like `Shell/AlertsE2ETests`) runs the built app on a hidden desktop with
  those devices and drives the window with posted keys (`E2ENative`). It checks that the window is on top, all
  on its screen and (where Windows allows it) left out of captures, that a click leaves the keyboard alone
  while it waits and records but not while she checks the recording, that pressing **Record** twice opens one
  window, that Esc closes it, that a recording of both devices is named, saved and added as a sound whose file
  holds 440 Hz and 880 Hz and no 660 Hz, that nothing is left in `runtime\recordings`, that quitting while it
  records closes it without asking, that **Record** and then **My recordings** come after **Browse** in every
  sound zone and in no other, and that a saved recording is kept in the library folder and counted on the **My
  recordings** button (0.14).
- My recordings (0.14), the library: `IRecordingLibrary` is one library for every recording. It's a singleton
  (`RecordingLibrary`, registered in `StorageRegistration` like `IMediaLibrary`) rather than a static class, so
  tests can fake it and it can say when it changes. `SoundRecorder.KeepCopyAsync` calls `AddAsync` before the page
  gets the file, so a new **Record** button can't forget to keep it. If keeping fails the sound still goes to the
  page as before, `RecordedSound.LibraryProblem` says why (`DropZone` shows it in a toast) and the log only says
  that a recording couldn't be kept. A sound is stored as `<32 lowercase hex id>.<wav|mp3|ogg>` in
  `AppPaths.RecordingLibraryDir` (`%APPDATA%\StreamStudio\recordings`, not in `media\`, which
  `MediaCleanupHostedService` empties of anything unreferenced at start-up, and not in `runtime\recordings`,
  which is cleaned after a day). The names, dates, lengths and SHA-256 hashes are in `library.json`
  (`AppPaths.RecordingLibraryIndexFile`, written with `JsonFile`), so a rename only changes the index. Every
  call returns a `RecordingResult`, `RecordingUse`, `RecordingAudio` or `ImportOutcome` carrying a
  `RecordingProblem`, and none throws: one lock guards the list, the file work runs on the thread pool, and
  `Changed` is raised after the lock is let go, on whatever thread made the change, so a listener marshals to
  its own thread (`DropZone` uses `InvokeAsync`). The index is untrusted. A path is only built from an id that
  is 32 lowercase hex characters and one of the three formats, never from anything the file says, a name goes
  through `RecordingNames.Sanitize`, and delete only touches the file of the entry it was asked about. Loading
  drops entries whose file is missing or empty, adopts a sound file it doesn't know (`MediaSniffer` has to agree
  it's a sound) as **Recovered sound**, deletes half-written `<id>.tmp` files, and moves a damaged list, or one
  from a newer version, aside (`library.json.corrupt-<stamp>` from `JsonFile`, or `library.json.keep-<stamp>`)
  before it writes anything. A load that fails reports `CouldNotAccess`, logs once and tries again after 5
  seconds. It only loads when a `Recordable` zone shows (`PrepareAsync`) or a recording is saved, never at
  start-up, and it holds up to 2,000 sounds (`LibraryFull`). Logs say that a recording was kept, renamed or
  deleted and how many, never a name or a path.
- My recordings (0.14), using, importing and playing: **Use** is `OpenForUseAsync`, which copies the master to
  `AppPaths.RecordingTempDir\<new 32-hex id>\<cleaned name>.<format>` and returns it as a `RecordedSound`.
  `DropZone.UseRecordingsAsync` hands those paths to `OnFiles`, the way a Browse pick goes, and calls `Discard`
  on each in a `finally`, so the six pages don't change and never see the master (a copy a crash leaves behind
  is cleaned up with the recorder's, which now also removes `.mp3` and `.ogg`). `SoundboardImporter` is
  **Import from soundboard**. It only reads the soundboards through `IStudioStateProvider` and the files in
  `media\`, whose media id has to be valid and whose path has to stay inside `AppPaths.MediaDir`, and names
  each sound from the soundboard (`SoundItem.Name`, else its original file name, else **Soundboard sound**).
  `ImportFilesAsync` skips what's already in the library by content hash, counts what couldn't be read and
  raises one `Changed`. `IRecordingPlayer` (`RecordingPlayer`) plays one recording at a time through
  `IRecordingOutput`: `SoundPlayerOutput` in the app, which plays a WAV from memory with `System.Media.SoundPlayer`
  so the sound goes to Windows' default output, or `SilentRecordingOutput` with `STREAMSTUDIO_TEST_FAKE_AUDIO=1`.
  It works out when a sound has ended from its length (an injected `TimeProvider`) and stops it when another
  starts, when the picker is disposed (it closes, or the page is left) and at quit
  (`App.StopRecordingPlaybackForQuit`). `RecordingsPickerPresenter` holds every word and format, `DropZone` draws
  the **My recordings** button and `RecordingsPicker.razor` the list. Tests: `Core.Tests/Recording/`
  (`RecordingLibraryTests`, `RecordingLibraryRecoveryTests`, `RecordingLibraryImportTests`,
  `RecordingFilesTests`, `SoundboardImporterTests`, `RecordingPlayerTests`, `SoundRecorderTests`),
  `Core.Tests/Presentation/Recording/RecordingsPickerPresenterTests` and `Core.Tests/Storage/AppPathsTests`.
- The camera window (0.14) has `Core.Tests/Engine/EngineFrameFeedServiceTests` (with the engine played by
  `FakeEngine`), `Core.Tests/Camera/CameraWindowControllerTests`,
  `Core.Tests/Presentation/Camera/CameraWindowPresenterTests`, `Core.Tests/Settings/CameraWindowSettingsTests`
  and `Core.Tests/Shell/CameraWindowPlacementTests`, plus two tests that are opt-in with
  `STREAMSTUDIO_INTEGRATION=1`:
  - `Engine/CameraWindowFeedIntegrationTests` also needs `STREAMSTUDIO_TEST_OBS_ZIP`. It drives the real
    engine through `EngineFrameFeedService` and reads the window's pictures from shared memory, with a color
    source outside the live scene standing in for her camera. It checks pixel by pixel that see-through parts
    are black and half see-through parts look as they do over an empty scene. It also checks that closing the
    window lets go of the source and stops the pictures, that deleting her camera (`RemoveInput`, or taking it
    out of its last scene) stops them and sends one `EngineFrameFeedChanged`, and that a source by that name
    coming back (Undo, or a rename) is shown again without being asked. It takes about 20 seconds and doesn't
    start while anyone on the PC is live.
  - `Shell/CameraWindowE2ETests` needs the three zips and a Release build, like `Shell/ChatPanelE2ETests`. It
    pops the window out in the built app and checks that window capture can list and show it, its picture
    pixel by pixel, **Bring to front**, the **Small** size, that it can't be minimized, its **×**, and that it
    opens again where she left it, also at start. It takes about half a minute.
- Text & banners for each scene, social media bars and scene titles: `TextItem.Scenes` is null for every scene
  (so a scene made later gets the text) and otherwise the names of the scenes it shows in. `SceneVisibility` reads
  and changes it (`IsShownIn`, `Set`, `CopyScene`, `RenameScene`) with `ListSelection`, the list where null means
  everything and that goes back to null once every entry is on (`SocialIds` is one too); an
  unknown scene (null) only shows the texts for every scene. `SceneVisibility.OnStream` gives each card its status
  by the overlay's rules (the scene on air and since when, `SceneIntroSeconds`, a social media bar's accounts), and
  `NextIntroEnd` tells `TextBanners` when to draw the cards again. `SceneRenameFollower` is a hosted service on
  `IObsConnection.EventReceived` (renames come through `HotkeyRenames`) that moves a renamed scene's texts, and
  `SceneSwitcher` copies them when a scene is duplicated. `LiveSceneTracker` (`ILiveSceneInfo`) follows
  `IObsStudio.StateChanged` for the scene on air and when it went on air. It finds `IObsStudio` late, in
  `StartAsync`, so Studio and the overlay never wait on each other. `OverlayHub` adds `scene`, `sceneSince` and
  `socialAccounts` (`SocialLinks.ForOverlay`) to the state it sends, and sends it again when the scene on air
  changes. In `overlay-renderer.js`, `textShown` decides what is on the stage for a scene (the editor passes
  `scene`, or `allScenes` for the full list; the stream follows the scene on air), `renderItems` plays a text's own
  animation when it comes onto the stage with a new scene or when its `sceneIntroSeconds` start, and a text that
  leaves fades out as before (one that comes back before its fade-out ends stays: `cancelExit` calls off its
  removal). `{scene}` is `TextWidgetTemplates.SceneNameWord`, and `StagePreview` / `StageEditor`
  take a `Scene` to draw one scene's texts. Social media accounts are `SocialLink`s in `StudioState.Socials`
  (`StudioAreas.Socials`, edited on `SocialAccountsCard`). `SocialNetworks` lists the 14 networks, and only Twitch has
  a logo file (`platform-twitch.svg`, served through `SocialNetworks.LogoFiles` and credited in
  `THIRD-PARTY-NOTICES.md`); `SocialLinks.Display` turns a typed name or pasted address into what viewers see.
  `SocialLinks.Remember` and `Restore` let **Undo** put a removed account back in the bars that had picked it, and
  `CanPickAccounts` keeps a bar's account list on its card while the bar has its own list. A
  `TextKind.Socials` item picks its accounts with `SocialIds` (null for every account that's on) and draws them as
  `SocialLayout.Scroll`, a continuous marquee, or `SocialLayout.Static`, which shrinks the words to fit.
  `LayoutBox.FreeSpotInSafeZone` looks down from where an item is meant to go and then up, nearest spot first, so a
  bar added beside a ticker at the bottom lands just above it. A duplicated text keeps clear of every text it shares
  a scene with (`StudioState.OccupiedBoxes(scene, text)`, `SceneVisibility.ShareAScene`), not only the texts in the
  scene picked on the page. Tests: `Core.Tests/Studio/` (`SceneVisibilityTests`,
  `SocialLinksTests`, `LayoutPlacementTests`), `Core.Tests/Obs/SceneFollowingTests`,
  `Core.Tests/Presentation/Widgets/WidgetsPresentationTests`, `Overlay.Tests/OverlayTests`, the scene and social
  media tests in `IntegrationTests/Overlay/OverlayPlaywrightTests` (opt-in with `STREAMSTUDIO_INTEGRATION=1`),
  `Overlay/overlay-scenes.test.mjs` and `Shell/TextBannersE2ETests`. That one has two opt-in tests like
  `Shell/ChatPanelE2ETests`: one gives each of three scenes its own texts and a social media bar, the other checks that
  the scene on air decides what shows and that a scene can be picked to delete.
- The page scripts have Node tests (`*.test.mjs` under `tests`, for example the chat panel's scrolling
  in `ChatPanel/chat-panel.test.mjs`, the overlay's chat in `Overlay/overlay-chat.test.mjs` and its scenes and
  social media bars in `Overlay/overlay-scenes.test.mjs`).
  `Overlay/overlay-interop.test.mjs` and the first test in `StageEditor/stage-editor-math.test.mjs` check
  that a preview or editor whose page was left before it started is skipped quietly. CI runs them all;
  locally, run `node --test` with their paths from the repo root.
- `Core.Tests/BuiltInObsWordingGuardTests` fails if text shown with the built-in engine says "OBS",
  except on an allowlist: copying from OBS, bringing changes over from OBS, **My own OBS (advanced)** and
  the Go Live warning that names OBS Studio when it's open.
- The Makeup and touch-up tests that need a real face are opt-in, because the portraits aren't kept in the
  repository. `Engine.Tests` runs the face models over public-domain portraits stored as raw pixels (see
  `FacePortraits`) when `STREAMSTUDIO_TEST_FACES` names the folder that holds them, and draws what it finds into
  `STREAMSTUDIO_TEST_FACES_OUT` when that names a folder too. `IntegrationTests/Engine/MakeupFilterIntegrationTests`
  runs the filter in the real engine: it needs `STREAMSTUDIO_INTEGRATION=1` and `STREAMSTUDIO_TEST_OBS_ZIP` like the
  other engine tests, `STREAMSTUDIO_TEST_FACE_IMAGE` (a photo of one face) for the face tests and
  `STREAMSTUDIO_TEST_FFMPEG_ZIP` for the recording test. `Shell/FaceLookEditorE2ETests` tries the editor and the
  **Makeup** switch in the real app.
- A makeup look file follows the same rules as the look files of the owner's ReelForge editor, so one works in
  both: strict JSON, the same limits and rounding, the same nine ready-made looks, **Strength of the whole look**
  scaling the shine, lip liner, sparkle and skin warmth as well as the colour, and **Who gets makeup** meaning the
  largest face, which only changes after another is 1.25 times bigger for half a second. `Core.Tests/FaceLooks`
  checks the file rules, and `Engine.Tests` the scaling (`MakeupUniformsTests`) and the main face
  (`FaceTrackerTests`). Change one side and the other has to change with it.
- The face models run on Microsoft's ONNX Runtime, which reports how it is used unless told not to.
  `Core.Tests/Repo/FaceModelPrivacyTests` keeps that off: models are opened in one place (`FaceModels`) and
  `OrtPrivacy` tells the runtime to stop reporting before the first one opens. The Engine test
  `Loading_the_models_tells_the_runtime_to_stop_reporting_usage` checks that it took effect.
  `Core.Tests/FaceLooks/FaceLookWordsTests` fails if a word in the editor sounds technical.

### Kick webhook development

`src/StreamStudio.KickWebhook` is an Azure Functions relay for read-only Kick chat. This requires a separately
deployed relay and a Kick webhook subscription for the broadcaster; subscription management is not yet built in.
Its `kick/webhook` endpoint checks Kick's signature and broadcaster ID before forwarding chat to SignalR.
Signed chat deliveries older than ten minutes are acknowledged without forwarding; deliveries more than two
minutes in the future are rejected. A shared, leased storage receipt suppresses repeat deliveries across Function
instances. If a send succeeds but its receipt cannot be saved, a retry can still deliver a duplicate; consumers
must also deduplicate chat by message ID.
`kick/negotiate` requires a Function key and supplies SignalR connection information. Configure the
identity-based `AzureSignalRConnectionString` settings and `KICK_BROADCASTER_ID` on the Function App. Create the
private `streamstudio-kick-deliveries` container in its `AzureWebJobsStorage` account and configure a lifecycle rule
to delete only that container's receipts after one day;
never commit keys or tokens. On the **Kick** page, enter the HTTPS `kick/negotiate` address and a Function key
from the Function App's App keys. The address and key are encrypted together for the current Windows user.
Open a chat view to read messages; they stay in the app, not on the on-stream picture. Automatic subscription
management is not implemented.

To connect a Kick account, set the exact localhost redirect shown on the **Kick** page in your Kick developer
app, then enter its Client ID and Client Secret on that page and approve the connection in your browser. The
secret and sign-in are encrypted for your Windows account. If the local port changes, update the redirect in
your Kick app before reconnecting. Stream Studio can read your live status and viewer count, update your title
on Go Live, and search for and change your category on the Kick page. Disconnecting deletes the local sign-in
and asks Kick to revoke it; if Kick cannot confirm revocation, remove the app's access in Kick too.

### Your own Twitch app

Stream Studio connects to Twitch through one Twitch app, registered by whoever releases a build. Its Client ID
is `TwitchClientId.BuiltIn` in `src/StreamStudio.Core/Platforms/Twitch/TwitchIds.cs`. It isn't a secret, and
there's no Client Secret anywhere: Stream Studio signs in with Twitch's Device Code Grant Flow, as a public
client. If you fork Stream Studio and release your own build:

1. Register your own app on [Twitch's developer console](https://dev.twitch.tv/console) with **Client Type**
   set to **Public**. Twitch's rules say a Client ID belongs to one application, so don't ship someone
   else's.
2. Put its Client ID in `TwitchClientId.BuiltIn`, and point `TwitchLinks.PrivacyNotice` (in the same file) at
   your own privacy notice.
3. Name the app something people will recognise: Twitch shows its name on the approval screen and under
   **Connections** in each user's settings.

Leave `TwitchClientId.BuiltIn` blank to ship without a built-in app. The Twitch page then walks each user
through registering their own, the way it did before 0.13.0.

### Packaging

```powershell
pwsh build/package.ps1
```

This publishes a self-contained win-x64 build and packs it with [Velopack](https://velopack.io)
(`vpk`, pinned in `.config/dotnet-tools.json`). The installer, portable zip and update packages
end up in `artifacts/releases`, and the script prints a SHA-256 hash for each file. Pass `-SignParams`
to code-sign with signtool. `LICENSE` and `THIRD-PARTY-NOTICES.md` are copied next to the app, so every
installer carries them.

A build made this way is for testing. If you upload it to a release by hand, it isn't an official release:
it has no build attestation (GitHub's signed record that this repository built the file), so it fails the
check in [Verify your download](SECURITY.md#verify-your-download).

Official releases come from the **Release** workflow (`.github/workflows/release.yml`). It runs only from
`main`, only after **Build and test** has passed on that exact commit, and only after the owner approves it.
GitHub builds the installer, writes `SHA256SUMS.txt` (the files' SHA-256 hashes), adds the build attestation
and makes a **draft** release. Nothing is public until the owner presses **Publish release**. To release:

1. Make sure `<Version>` in `Directory.Build.props` is the version you want, for example `0.14.0` (change it
   in a pull request if not), and that **Build and test** is green on the latest commit on `main`.
2. On GitHub, open **Actions**, choose **Release**, click **Run workflow**, keep the branch on `main`, type
   the version exactly as it is in `Directory.Build.props`, and click **Run workflow**.
3. GitHub waits for approval before it builds anything. Open the run, click **Review deployments**, tick
   **release** and click **Approve and deploy**.
4. When the run is green, open the draft under **Releases** and look it over. It holds the installer, the
   portable zip, the update packages and `SHA256SUMS.txt`.
5. Click **Publish release**.

The run stops before it builds anything if the version doesn't match `Directory.Build.props`, if **Build and
test** hasn't passed on that commit, or if the version's tag (like `v0.14.0`) already exists.

The installed Windows app reads the Velopack `releases.*.json` files from this repository's public GitHub
Releases feed. By default it checks when it opens and once every 24 hours, downloads the newest stable package
in the background, then shows **Restart and update** at the top of the app. Nothing is installed until that
button is pressed. **Settings → App → Download app updates automatically** turns the feed checks off; **Check now**
still allows a manual check. Portable and development copies never use this update path. Keep the installer,
portable zip, `.nupkg`, and `releases.*.json` assets together on every published release: GitHub, not a separate
server, is the feed.

A fork can use the same workflow: run `pwsh build/github-security.ps1 -Repo your-name/your-fork -Apply` once
to set up its **release** approval (it also switches on the repository's other GitHub protections). The
workflow embeds that fork's repository as the update feed, so its installed app never follows the upstream
feed. A local fork build can do the same with
`pwsh build/package.ps1 -UpdateFeedUrl https://github.com/your-name/your-fork`.

### Managed deployment

A GitHub-hosted Actions runner cannot install software on your PC. The **Install Stream Studio**
workflow is available as an organization/enterprise deployment pattern, but a self-hosted runner is
not currently an approved default for this repository. `ghuumi/StreamStudio` is a user-owned public
repository, where GitHub runner groups are unavailable. A label such as `streamstudio-deploy` is only
job routing: it does **not** authorize which repository workflows can run as the PC's user. Do not
register a repository-level runner or run this workflow against one here.

For managed PCs, package and approve `build/install-latest.ps1` in Intune, Configuration Manager or
another endpoint-management product. The script needs 64-bit Windows, PowerShell 7 and a current
GitHub CLI with attestation verification support. Pin it in the deployment package rather than
fetching unreviewed code at installation time. The package runs in the logged-on user's context,
not as `SYSTEM`, because the Velopack package installs per user. For a local test, sign in to GitHub
CLI once, then run:

```powershell
pwsh .\build\install-latest.ps1 -WhatIf
pwsh .\build\install-latest.ps1 -Release v0.14.0
```

Run it in the logged-on user's context, not as `SYSTEM`. When an install is needed, `-WhatIf` still
downloads both fixed release assets and checks the SHA-256. It resolves the selected release tag to
its full commit SHA and verifies that the attestation came from that exact commit and
`.github/workflows/release.yml` on `main` on GitHub-hosted infrastructure. Only then is the installer
eligible to run; `-WhatIf` skips that final step. If the selected version is already installed, the
script exits without downloading or reinstalling. It refuses a draft, prerelease, missing release
asset, checksum mismatch, wrong source commit or workflow, a rollback without `-Force`, and a real
install while `StreamStudio.exe` is running. `-Force` never bypasses these trust or running-app checks.

If an organization or enterprise owns the repository and intentionally approves a self-hosted runner,
use the checked-in workflow only after all of these controls are in place:

1. Create an organization/enterprise runner group named `streamstudio-deploy`. Give it access only to
   the deployment repository, and set workflow access to
   `OWNER/REPOSITORY/.github/workflows/install-latest.yml@refs/heads/main`. Only jobs directly in that
   workflow at that ref may use the group.
2. Register the target PC with `--runnergroup streamstudio-deploy`; keep the standard `self-hosted`,
   `Windows` and `X64` labels and add `streamstudio-deploy`. The workflow selects both the group and
   labels, so a label-only runner in the repository's default group is ineligible. Run the service as
   the Windows user who should own the app.
3. Protect the `streamstudio-deploy` environment with required reviewers and a `main` deployment
   branch rule, and do not add secrets. The job guard, environment and read-only token are additional
   controls; none replaces the runner-group workflow restriction.
4. Dispatch from `main` with `dry_run` on, approve the environment job and review the verification
   summary before dispatching an installation with an exact release tag.

If that runner-group setup is unavailable, use endpoint management as above. The other approved
alternative is an isolated private deployment repository with no contribution or pull-request
workflows, owner-controlled workflow dispatch, and no shared repository-level runners. Pin an
approved copy of this script there; do not expose that deployment repository or its runner to
untrusted workflows.

For a fleet, use the existing enterprise endpoint-management tool rather than putting a shared
self-hosted runner on every endpoint. Promote an exact version through test, pilot and production
rings; keep the approval and workflow run as the change record; record the installed product
version in the endpoint inventory; and use `-Force` only in a separately approved rollback or repair.
The same script always selects the fixed `StreamStudio-win-Setup.exe` and
`SHA256SUMS.txt` assets, deletes its temporary download directory and never uses a draft release.

The installer puts the app in `%LOCALAPPDATA%\StreamStudio\current`, and the app keeps its downloaded
tools, logs and browser data in `%LOCALAPPDATA%\StreamStudioData`, which updates leave alone. Next to
the `current` folder, Velopack
adds a small launcher named after the package title, `Stream Studio.exe` (with a space), which always
starts the newest installed version. "Start with Windows" points at that launcher. If it isn't there
(for example after a title change), it tries `StreamStudio.exe` in the same folder, then the app
itself.

The **Build and test** workflow (`.github/workflows/ci.yml`) builds and tests every push to `main` and
every pull request. Run it by hand (Actions → Build and test → Run workflow) to also build the
installer, for testing; download it from the run's **StreamStudio-installer** artifact. The artifact is
kept for 7 days, so download it within a week. People should get Stream Studio from **Releases**.

Dependabot (`.github/dependabot.yml`) opens a pull request each week for newer GitHub Actions and NuGet
packages, and never merges anything itself: merge one only when its **Build and test** check is green.
`Directory.Packages.props` keeps the ASP.NET Core and Extensions packages on the 10.0.9 servicing band so they
match the shared framework the app runs on, so take extra care with a bump there.

### Licences

Third-party components and their licences are listed in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md),
including the two face-finding models and the library that runs them, which come with the installer for
[Makeup and touch-up](#makeup-and-touch-up).
FFmpeg, MediaMTX and the video engine (OBS Studio 32.2.2, including game capture's helper files) aren't
included in the installer: the app downloads them on first run, and Settings → About shows their
versions, licences and source links.

**Stream Studio's own licence:** Stream Studio is free software under the GNU General Public License,
version 3 or later (the [LICENSE](LICENSE) file, which the installer also puts next to the app). The video
engine runs libobs, the engine inside OBS Studio, which is licensed under the GNU GPL, version 2 or later, so
Stream Studio has to be released under a compatible licence, and the GPL version 3 or later is one. You can
use it, change it and share it under those terms, source code included. This isn't legal advice: if you plan to
sell Stream Studio or build something on it, read the licence or ask a lawyer.
