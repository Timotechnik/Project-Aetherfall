# Headless Linux Android Builds

## Persistent user service

The on-demand `ops/systemd/aetherfall-android-build.service` verifies the generated offline voice pack and project validators, builds the ARM64 APK with Unity 6000.3.31f1 (Unity 6.3 LTS), then checks the binary manifest, aligns, and verifies its signature. The build explicitly targets Android API 37 / compile SDK 37 with minimum API 25 (Android 7.1), and is limited to two Unity job workers. It contains no account password, license secret, OAuth token, or keyring passphrase. If Unity emits an unsigned APK, the helper creates a random temporary test key in a `0700` directory, keeps its password in process memory, and removes the key after signing; those fallback builds have changing certificates and require uninstalling an older build before installing a newer one. Already signed Unity output is verified and preserved.

Install and run it for the current server account:

```sh
mkdir -p ~/.config/systemd/user
install -m 0600 ops/systemd/aetherfall-android-build.service ~/.config/systemd/user/aetherfall-android-build.service
loginctl enable-linger "$USER"
systemctl --user daemon-reload
systemctl --user start aetherfall-android-build.service
systemctl --user status aetherfall-android-build.service
```

Linger starts the per-user systemd manager after reboot without a persistent SSH connection. The build is on demand, not automatically run at every boot. Logs are available with `journalctl --user -u aetherfall-android-build.service`; the detailed Unity editor log is under `~/.local/state/aetherfall/`.

The unit's project and Editor paths match the current server checkout and Unity installation; adjust those paths if either is moved. The installed Android toolchain is SDK Platform 37, Build Tools 36.0.0, NDK r27c, Platform Tools 37.0.1, and OpenJDK 17. It expects the checked-in Unity package lock, Android build-tools, `keytool`, and `ffmpeg` to remain installed. `Assets/Resources/Voice/` is Git-ignored: this service verifies the existing local pack, which survives a reboot on the same filesystem, but does not synthesize it. A fresh checkout needs `espeak-ng` and `ffmpeg` to regenerate the pack; `espeak-ng` is not installed on this server.

## Unity Personal licensing limits

The local named-user entitlement is stored at `~/.config/unity3d/Unity/licenses/UnityEntitlementLicense.xml`; the Editor can build from that local entitlement without a fresh Unity CLI browser login on every build. Any Unity CLI OAuth account session is separate and belongs in the encrypted GNOME Keyring; account-management commands need that keyring unlocked, but the build unit does not contain or unlock its passphrase.

Unity Personal is not an indefinitely offline license. Unity's current support documentation states a 30-day offline grace period and requires the Editor to connect to Unity at least once within that period. After the grace period, a network connection is necessary to restore access; a systemd unit cannot bypass that restriction. Sources: [Unity Personal offline grace period](https://support.unity.com/hc/en-us/articles/23956583533844-Named-User-licensing-NUL-FAQ) and [Unity license file locations](https://docs.unity.com/en-us/engine/6000.5/manual/get-started/install-and-upgrade/licenses-and-activation/activation-faq).

## Current server verification (2026-12-18)

- `unity license status` reports `Unity Personal / Assigned`; the local entitlement file is mode `0600`, and its parent Unity configuration directory is mode `0700`.
- `unity auth status` currently reports `not signed in` (exit 3). The Licensing Client log records refresh attempts failing with HTTP 401 `Token not found in cache` and `No ULF license found`; the Entitlements Audit log has no matching license errors. These refresh errors did not block this build, but unattended future license renewal is not established.
- `loginctl` reports `Linger=yes`. The installed systemd user unit completed with `Result=success` and `ExecMainStatus=0` without starting another OAuth browser login.
- The installable ARM64 test APK is `build/Android/ProjectAetherfall.apk`: 35,623,783 bytes, SHA-256 `10d8a5a52a264fb057b5e92055118a1358e874a9cc454d0f8b2e13a882c9d80b`. Android Build Tools 36.0.0 report `minSdk=25`, `targetSdk=37` (Android 17), `compileSdk=37`, and `android:appCategory=game`; the package contains only the `INTERNET` permission and no local-network or other sensitive runtime permission. Source review found no networking, analytics, advertising, microphone, camera, or location API use; Unity Analytics and hardware-statistics submission are disabled in project settings.
- The APK contains ARM64-only Unity libraries, passes ZIP alignment, and verifies with APK Signature Scheme v2. Its certificate is the local Android Debug key (SHA-256 `8e0f502169b3a940142f7ff565c5b1868931df32f3d17e563728c005680a0ecb`); this is a test signing certificate, not a Play release/upload key.
- Unity 6.3 requires Android 7.1 / API 25 or newer; API 24 support is no longer available with this Editor. `adb devices` reports no connected device, so physical installation, Play Protect behavior on the target phone, and runtime checks remain unverified.
- The screenshot-based software-rendered gameplay check and its incomplete HUD/device acceptance are recorded in [`GRAPHICS_VISUAL_CHECKPOINT.md`](GRAPHICS_VISUAL_CHECKPOINT.md); this APK is an intermediate test candidate, not a graphics-complete release.

A real host reboot is deliberately not initiated because it would interrupt this shared development environment. The successful user-service run and `Linger=yes` verify unattended execution through the persistent user manager, but do not constitute a cold-boot test. Unity Personal also requires internet contact within every 30-day period as documented above.