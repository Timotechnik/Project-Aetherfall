# Project Aetherfall

Unity-2022-LTS-Prototyp nach dem Aetherfall-Code- und CI/CD-Paket. Die Szene
„Sektor 09“ verbindet Kampagnenstatus, fünf Waffentypen, zwei Gegnertypen,
Buggy mit Magnetwinde und die Demo-Abfolge Relais → Tresor → Werkbank.
Die Kampagne mit sechs Akten, die große Hub-Welt, die weiteren Tresore und
die Produktions-Assets sind im PDF beschrieben und fehlen in diesem Stand.

## Unity

1. Unity 2022.3.62f1 über den Unity Hub installieren. Für lokale Exporte die
   gewünschten Plattformmodule hinzufügen. Für Android werden auch SDK, NDK
   und OpenJDK benötigt.
2. Den Repository-Ordner mit Unity Hub öffnen. In Unity
   `Assets/Scenes/Main.unity` öffnen und **Play** drücken.
3. **Aetherfall → 1. Komplette Test-Welt generieren** speichert auf Wunsch
   die Demo-Objekte zur Bearbeitung direkt in der Szene. Unity fragt vor
   dem Ersetzen der vorhandenen Szene nach.

**Windows** – WASD oder Pfeiltasten zum Bewegen, Maus zum Umsehen,
Linksklick zum Schießen, R zum Nachladen, 1–5 zum Waffenwechsel, G für den Kinetik-Handschuh zum Heranziehen von Kisten, E zur
Interaktion. Im Buggy Shift für Boost, Leertaste zum Bremsen und
Rechtsklick für die Magnetwinde.

**Android** – Links unten bewegen, auf der freien Fläche wischen zum
Umsehen. Die Schaltflächen steuern Schießen, Nachladen, Interaktion,
Waffenwechsel, Handschuh, Boost, Bremse und Winde.

## GitHub Actions

Unter **Settings → Secrets and variables → Actions** die Secrets
`UNITY_LICENSE`, `UNITY_EMAIL` und `UNITY_PASSWORD` für die
[GameCI-Aktivierung](https://game.ci/docs/github/activation/) anlegen.
Die Lizenz und Zugangsdaten gehören ausschließlich in die GitHub-Secrets.

Ein Push auf `main` oder **Actions → Build Project Aetherfall → Run workflow**
prüft die Konfiguration und startet anschließend Windows x64 und Android ARM64.
Nach einem erfolgreichen Lauf stehen beide Archive unter **Artifacts**.
Für Windows das gesamte Archiv entpacken und `ProjectAetherfall.exe` aus
dem entpackten Ordner starten. Android erhält eine Test-APK.
