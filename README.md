# Project Aetherfall

First-Person-Sci-Fi-Prototyp mit vier generierten Zonen, sechs Story-Akten,
fünf Waffentypen, Kinetik-Handschuh, Gegnern und Buggy. Lore-Terminals,
Tresore und sechs Relais liefern Einträge und Upgrade-Kerne für das Datapad.
Im sechsten Akt öffnet sich die Begegnung mit dem dreiphasigen Archon-Kern.
Aetherfall verwendet prozedurale Modelle und Audio. Die Spielzeit hängt vom
Durchlauf ab.

## Lokal mit Unity starten und bauen

1. Im Unity Hub **2022.3.40f1** installieren und dieses Repository als Projekt öffnen.
2. **Assets/Scenes/MainWorld.unity** laden und **Play** drücken. Die Szene
   erzeugt die Welt beim Start.
3. Für einen lokalen Build **File → Build Settings** öffnen, **Windows x86_64**
   oder **Android** wählen und **Build** anklicken. Die entsprechenden Module
   im Unity Hub ergänzen. Android benötigt zusätzlich SDK, NDK und OpenJDK.
4. Zum Neuanlegen der Startszene steht **Aetherfall → 1. Generate Complete
   Playable Scene** zur Verfügung. Die eingecheckte Startszene ist bereits
   unter den Build-Szenen registriert.

Unter Windows: WASD/Pfeiltasten bewegen, Maus blickt, Shift sprintet, Leertaste
springt, Linksklick feuert, R lädt nach, 1–5 oder Mausrad wechseln die Waffe.
G oder Rechtsklick aktiviert den Handschuh. Linksklick wirft gehaltene
Objekte. E aktiviert Relais und wechselt zwischen Fahrer- und Fußmodus.
Im Buggy nutzt Shift den Boost und Rechtsklick die Magnetwinde. Tab öffnet
das Datapad, Esc pausiert und F5 speichert. Auf Android stehen dafür
Touch-Schaltflächen bereit.

## GitHub Actions

Ein Push auf `main` oder `master` startet den Workflow **Build Project
Aetherfall (Windows EXE & Android APK)**. Unter **Actions → Run workflow** kann
er manuell gestartet werden.

Für GameCI die [Unity-Aktivierung](https://game.ci/docs/github/activation/)
einrichten. Unter **Settings → Secrets and variables → Actions** die
Repository-Secrets `UNITY_LICENSE`, `UNITY_EMAIL` und `UNITY_PASSWORD`
hinterlegen. Bei fehlenden Secrets stoppt die vorgeschaltete Lizenzprüfung.
Für einen lokalen Unity-Build genügen die lokal aktivierte Unity-Installation
und die Plattformmodule.

Nach einem erfolgreichen Lauf stehen folgende **Artifacts** zur Verfügung:

| Artifact | Inhalt |
| --- | --- |
| `ProjectAetherfall-Windows` | `ProjectAetherfall.exe` und erforderliche Unity-Laufzeitdateien. Das vollständige Archiv entpacken. |
| `ProjectAetherfall-Android` | `ProjectAetherfall.apk` für einen ARM64-Testbuild. |
