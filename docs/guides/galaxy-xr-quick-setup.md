# Samsung Galaxy XR - Quick Setup Guide, Tips and Known Problems

What we learned getting a Samsung Galaxy XR (model **SM-I610**) working as an
Android XR development device with Unity, written so you can skip the hours we
lost. Commands are for **Git Bash on Windows**; they also work in a macOS or
Linux shell.

---

## TL;DR - the five things that will save you the most time

1. **Use wireless ADB, not USB.** On our PC the headset over USB-C was never
   recognised ("Device Descriptor Request Failed" / "device not recognized"),
   even after installing Samsung USB Driver 1.9.5.0 and trying several cables
   and ports. Wireless debugging worked first time and has been reliable.
2. **The wireless debugging port changes** after the headset sleeps, reboots or
   changes Wi-Fi. If `adb connect` says *"actively refused"*, look up the
   current IP:port on the headset - don't keep retrying the old one.
3. **Unity kills the adb server when a build finishes**, which drops the
   headset. Start Unity with `ANDROID_ADB_SERVER_PORT=5038` (section 6) and the
   connection survives builds.
4. **The PC, the headset and anything they talk to (robot, server) must be on
   the same Wi-Fi network.** A headset on the wrong network fails exactly like
   a broken app.
5. **If nothing virtual shows up - even in builds that used to work - restart
   the headset.** It is not your code.

---

## 1. On the headset: enable developer mode and wireless debugging (once)

1. Connect the headset to Wi-Fi (the same network as your PC).
2. Open **Settings → About** (the software information page) and tap
   **Build number** seven times until it says you are a developer. Menu names
   can differ slightly between software versions.
3. Open **Settings → Developer options** and turn on **Wireless debugging**.
   Accept the prompt to allow it on this network.
4. Tap **Wireless debugging** (the words, not the switch) to open its page.
   You will use two different things on it:
   - **IP address & Port** at the top - this is what you **connect** to.
   - **Pair device with pairing code** - opens a dialog with a 6-digit code
     and a **different, temporary port**. This is only for **pairing**.

> Mixing up the pairing port and the connect port is the most common
> mistake. `adb connect` to the pairing port is refused.

---

## 2. On the PC: install adb (once)

Either:

- **Android SDK Platform-Tools** from
  https://developer.android.com/tools/releases/platform-tools - unzip and add
  the folder to `PATH`, or
- **Unity's bundled adb**, if you have Unity installed (no extra download):

```bash
cd "/c/Program Files/Unity/Hub/Editor/6000.4.2f1/Editor/Data/PlaybackEngines/AndroidPlayer/SDK/platform-tools"
./adb version
```

Use **one** adb everywhere. Two different adb versions (Unity's, Platform-Tools,
scrcpy's own copy) kill each other's server, and your headset connection with
it.

**Windows Firewall** - if pairing or connecting times out, allow adb (run Git
Bash as Administrator):

```bash
netsh advfirewall firewall add rule name="ADB" dir=in action=allow protocol=TCP localport=5037
netsh advfirewall firewall add rule name="ADB_out" dir=out action=allow protocol=TCP localport=5037
```

**Same network check** - the first three numbers of the PC and headset IPs
should match (e.g. both `192.168.1.x`):

```bash
ipconfig | grep "IPv4"
```

(The headset's IP is on its Wireless debugging page.)

---

## 3. Pair and connect

**Pair - once per PC** (use the pairing dialog's IP:port and code):

```bash
adb pair 192.168.1.102:37123
# Enter pairing code: 123456
# Successfully paired to 192.168.1.102:37123
```

**Connect - every session** (use the main page's IP & Port):

```bash
adb connect 192.168.1.102:42395
adb devices
# 192.168.1.102:42395    device
```

**Find the headset without reading the port off the screen** - adb can
discover it on the network:

```bash
adb mdns services
```

**Disconnect** when you are done:

```bash
adb disconnect 192.168.1.102:42395
```

Status meanings in `adb devices`: `device` = ready; `unauthorized` = accept
the prompt in the headset; `offline` = disconnect and connect again.

---

## 4. Everyday commands

Replace `com.your.app` with your app id (Unity: *Player Settings → Package
name*, or the build profile's override - check which one wins, ours differed).

```bash
# install or update an APK (-r keeps app data)
adb install -r path/to/app.apk

# launch a Unity app
adb shell am start -n com.your.app/com.unity3d.player.UnityPlayerGameActivity

# stop it / uninstall it
adb shell am force-stop com.your.app
adb uninstall com.your.app

# Unity log only (clear first, then reproduce, then dump)
adb logcat -c
adb logcat -d -s Unity > unity.log

# live Unity log
adb logcat -s Unity

# everything (for crashes)
adb logcat -d > full.log

# headset IP and Wi-Fi network name
adb shell "ip -4 addr show wlan0 | grep inet"
adb shell "dumpsys wifi | grep -m1 'mWifiInfo SSID'"

# pull headset screenshots (system screenshot gesture saves them here)
adb shell ls -t /sdcard/DCIM/Screenshots | head
adb pull /sdcard/DCIM/Screenshots/<file>.jpg .
```

Git Bash rewrites paths that start with `/` (so `/sdcard/...` reaches adb as
`C:/Program Files/Git/sdcard/...`). If `adb pull /sdcard/...` says the file
does not exist, prefix the command with `MSYS_NO_PATHCONV=1`.

**Mirror the headset on the PC** with scrcpy (free). Point it at your adb so it
does not start its own and drop the connection:

```bash
winget install Genymobile.scrcpy
ADB="$(which adb)" scrcpy --no-audio --max-size 1920
```

---

## 5. Wired ADB - what we tried

Kept here so you do not repeat it:

- USB-C from the headset to a Windows 11 PC: "device not recognized" /
  "Device Descriptor Request Failed".
- Samsung USB Driver 1.9.5.0 installed: no change.
- Several cables and ports: no change. A charge-only cable gives the same
  error, so try a known **data** cable once - but if it still fails, go
  wireless and move on.

---

## 6. Unity builds (Unity 6 + OpenXR + Android XR)

**Keep the headset connected across builds.** Unity's Android support runs
"Killing ADB server" when the editor quits or a batch build ends, which drops
a wireless headset. Give Unity its own adb server port:

```bash
ANDROID_ADB_SERVER_PORT=5038 "/c/Program Files/Unity/Hub/Editor/6000.4.2f1/Editor/Unity.exe" -batchmode -quit -projectPath <project> -executeMethod <YourBuildScript.Build>
```

For the interactive editor, set `ANDROID_ADB_SERVER_PORT=5038` as a Windows
user environment variable before starting Unity Hub, then use your own adb
(port 5037) to install.

**Build size:** our APK is ~265 MB; GitHub refuses files over 100 MB in plain
git - use Git LFS or a release if you need to share builds.

**Project settings that worked:** XR Plug-in Management → Android → OpenXR;
Android XR feature group; **Hand Interaction Profile**; Hand Tracking
Subsystem; Vulkan first in Graphics APIs; URP.

**Build profile quirk:** Unity repeatedly drops `XRGeneralSettingsPerBuildTarget`
and `OpenXR Package Settings` from *Preloaded Assets* in the Android XR build
profile. If XR stops initialising (app runs flat or black), check that list
and put them back.

---

## 7. Development tips and known problems

**Display / runtime**

- **Nothing virtual visible, even with an old build that worked** → restart
  the headset. After many app crashes on exit the compositor stopped showing
  app content while the app was still rendering at 72 fps.
- **Stopping AR image (marker) tracking crashes the XR runtime.** Disabling
  `ARTrackedImageManager` at runtime, reloading the scene, or a normal app exit
  aborts in `oxr_xrDestroyTrackableTrackerANDROID` (SIGABRT). Don't disable the
  manager - disable the scripts that use it. To "go back to the menu" we
  relaunch the app from a helper activity in a separate process that kills the
  app (so its shutdown never runs) and starts it again.

**Hands and input**

- **Hand pinch on world-space UI:** at runtime XR Interaction Toolkit swaps the
  EventSystem's module for `XRUIInputModule`, so clicks come from the ray
  interactor's **UI Press** input. Ours was wired to *Activate* (controller
  trigger only): the ray hovered the menu (white line) but pinch never clicked.
  Point it at `XRI Right Interaction/UI Press`, which has the hand binding.
- **Closing a pinch drags the hand's aim ray down a few cm.** Small buttons
  get the press but lose the release, so nothing clicks. Make targets big
  (≥ 6-8 cm at arm's length), or act on pointer-down, or accept a pinch if the
  ray was on the target in the last ~0.4 s.
- **Pinch with the palm facing away.** Palm towards you opens the system menu.
- **Holding a Samsung controller** can switch the headset off hand tracking.
  Put them down when testing hands.
- **Bluetooth gamepads** (we used an 8BitDo Ultimate 2C on its Bluetooth
  setting) pair in the headset's Bluetooth settings and appear in Unity's Input
  System as a normal `Gamepad`.
- Unity Input System actions read 0 until `.Enable()`d - indistinguishable from
  a centred stick.

**Camera, depth and AI**

- AR Foundation's CPU camera image is **not supported** on Android XR. We read
  the passthrough camera with `WebCamTexture` instead.
- Depth ray casts (`TrackableType.Depth`) need the
  `android.permission.SCENE_UNDERSTANDING_FINE` runtime permission; planes work
  with the coarse one.
- **Apps cannot use the Hexagon NPU** on the retail headset (SELinux denies the
  DSP device to apps; no NNAPI driver). Run models on the GPU (Unity Sentis /
  Inference Engine) - a YOLO11n at 320 px ran at ~170 ms per frame.
- AprilTag marker tracking (36h11) works through the Android XR trackables
  extension.

**Unity gotchas we hit**

- `Shader.Find` at runtime can return a shader stripped from the build →
  invisible objects. Reference a material asset from the scene instead.
- `Start()` runs at scene load, before a user picks anything from your menu -
  don't make mode decisions there.

**Networking**

- PC on Ethernet to a test router (no internet) **and** home Wi-Fi at the same
  time works, as long as the two networks use different ranges (e.g.
  `192.168.2.x` vs `192.168.1.x`). If internet stops working, tell Windows to
  prefer Wi-Fi (admin PowerShell):
  `Set-NetIPInterface -InterfaceAlias "Ethernet" -InterfaceMetric 50`
- The Ethernet adapter showing `169.254.x.x` means no router answered - check
  the cable is in a **LAN** port, not WAN/Internet.

---

## 8. Troubleshooting table

| Symptom | Fix |
|---|---|
| `adb connect` "actively refused" | Port changed or you used the pairing port - read **IP address & Port** on the Wireless debugging page again |
| `adb connect` hangs / times out | Different network, firewall (section 2), or headset asleep - wake it |
| `adb devices` empty after a Unity build | Unity killed the adb server - `adb connect` again, and use `ANDROID_ADB_SERVER_PORT=5038` from now on |
| `unauthorized` | Accept the prompt in the headset |
| `more than one device/emulator` | Add `-s <serial>` after `adb` |
| `INSTALL_FAILED_UPDATE_INCOMPATIBLE` | Different signing key - `adb uninstall <app id>` first |
| App installs but shows nothing | Restart the headset; check Preloaded Assets (section 6) |
| App crashes when leaving a mode / on exit | AR image tracking being stopped (section 7) |
| Hand ray hovers UI but pinch does nothing | Ray interactor UI Press wired to the wrong action (section 7) |
| Can't reach a robot/server from the app | Headset on a different Wi-Fi - check its SSID (section 4) |
