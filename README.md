# AppLauncher

Desktopový launcher pro .NET repozitáře. Na jednom místě zobrazí všechny projekty ve tvých repozitářích, spustí je přes `dotnet run` s vybraným launch profilem, streamuje jejich log a ukáže git diff — bez otevírání Visual Studia.

[![release](https://img.shields.io/github/v/release/kopeckyrobin/AppLauncher)](https://github.com/kopeckyrobin/AppLauncher/releases/latest)
[![build](https://github.com/kopeckyrobin/AppLauncher/actions/workflows/release.yml/badge.svg)](https://github.com/kopeckyrobin/AppLauncher/actions/workflows/release.yml)
![platform](https://img.shields.io/badge/platform-Windows%2010%2F11%20%7C%20macOS-blue)
![dotnet](https://img.shields.io/badge/.NET-10-512BD4)

<!-- Screenshot: nahraj obrázek do docs/screenshot.png a odkomentuj řádek níže.
![AppLauncher](docs/screenshot.png)
-->

---

## Proč to existuje

Když máš deset mikroslužeb ve třech repozitářích, spouštění přes Visual Studio znamená deset otevřených instancí a hledání, který port patří které službě. AppLauncher naskenuje kořenovou složku repozitářů, najde spustitelné projekty podle jejich `launchSettings.json` a dá ti nad nimi jeden seznam se stavem, logem a odkazem na běžící endpoint.

## Funkce

| Oblast | Co umí |
|---|---|
| **Skenování** | Projde repozitáře, načte `.sln` / `.slnx`, vytáhne `.csproj` a jejich launch profily |
| **Spouštění** | `dotnet run` s vybraným profilem, přepínání profilů, více aplikací současně |
| **Log** | Živý stdout + stderr, fulltextové hledání s čísly řádků, kopírování do schránky |
| **Endpointy** | Z logu vytáhne `Now listening on…`, zobrazí porty a otevře URL v prohlížeči |
| **Git** | Diff pracovního stromu i posledních 50 commitů, inline / side-by-side, minimapa změn |
| **Commit & push** | `add --all` → `commit` → `push --set-upstream` přímo z aplikace |
| **Stash / fetch / push** | `stash push -u` a pop / apply / drop, `fetch --prune`, `pull --ff-only`, samostatný push |
| **Běh na pozadí** | Zavření okna nechá aplikaci běžet v tray (Windows) / v horní liště (macOS), běžící projekty jedou dál |
| **Aktualizace** | Velopack, automatická kontrola GitHub Releases, jedním kliknutím stáhne a restartuje |

## Instalace

**Požadavky pro běh aplikace:** Windows 10 verze 1809 (build 17763) nebo novější. Nic dalšího — instalátor je self-contained.

**Požadavky pro spouštěné projekty:** [.NET SDK](https://dotnet.microsoft.com/download) v `PATH` (aplikace volá `dotnet run`) a [Git](https://git-scm.com/) v `PATH`, pokud chceš používat diff panel.

### Windows

Stáhni `AppLauncher-win-Setup.exe` z [posledního release](https://github.com/kopeckyrobin/AppLauncher/releases/latest) a spusť ho. Instaluje se per-user do `%LocalAppData%\AppLauncher` a **nevyžaduje administrátorská práva**.

> Aplikace není code-signed, takže SmartScreen při první instalaci zobrazí varování — *Více informací* → *Přesto spustit*.

Alternativa bez instalace: `AppLauncher-win-Portable.zip` ze stejného release. Portable verze se ale sama neaktualizuje.

### macOS

**Požadavky:** macOS 12 Monterey nebo novější, Apple Silicon (arm64).

Stáhni `AppLauncher-osx-Setup.pkg` z [posledního release](https://github.com/kopeckyrobin/AppLauncher/releases/latest) a spusť ho. Instaluje se per-user do `~/Applications/AppLauncher.app`, **nevyžaduje administrátorská práva** a po dokončení se aplikace sama spustí. Aktualizace pak běží stejně jako na Windows (Velopack, tlačítko v pravém horním rohu) — bundle patří tobě, takže ho updater přepíše bez hesla.

> Balíček není podepsaný Developer ID ani notarizovaný, takže Gatekeeper ho při prvním otevření zablokuje (na macOS 15+ už nefunguje ani pravé tlačítko → Otevřít). Dialog zavři tlačítkem **Hotovo**, pak otevři *Nastavení systému* → *Soukromí a zabezpečení* → **Přesto otevřít**. Nebo karanténu odstraň v terminálu: `xattr -d com.apple.quarantine ~/Downloads/AppLauncher-osx-Setup.pkg`. Samotná aplikace je podepsaná ad-hoc, aktualizace už žádné varování nevyvolají.

Alternativa: `AppLauncher-osx-Portable.zip` — rozbal a přesuň `AppLauncher.app` do složky, do které můžeš zapisovat (např. `~/Applications`); jinak se nebude moct aktualizovat. Stažený zip macOS označí karanténou, první spuštění tedy taky povol přes *Soukromí a zabezpečení* → **Přesto otevřít** (nebo `xattr -dr com.apple.quarantine ~/Applications/AppLauncher.app`).

Aplikace spuštěná z Finderu nebo Docku dostane od systému jen minimální `PATH`. AppLauncher proto při startu převezme `PATH` z tvého přihlašovacího shellu (`$SHELL -ilc`) a doplní obvyklá umístění .NET SDK (`/usr/local/share/dotnet`, `~/.dotnet`, Homebrew). Když `dotnet` leží mimo výchozí `/usr/local/share/dotnet`, nastaví i `DOTNET_ROOT`, aby se spuštěné apphosty našly runtime.

## Rychlý start

1. Spusť AppLauncher. Ve výchozím stavu skenuje `%UserProfile%\source\repos` (na macOS `~/Developer`, pokud existuje, jinak `~/source/repos`).
2. Není-li to tvoje složka, klikni na cestu v hlavičce a vyber jinou — volba se uloží.
3. Rozbal repozitář, u projektu vyber launch profil a klikni **Run**.
4. Log běží v pravém panelu. Jakmile se objeví `Now listening on`, u projektu se zobrazí port a odkaz na otevření v prohlížeči.
5. **Stop** ukončí proces včetně potomků. **Stop all** ukončí všechno.

## Jak funguje skenování

Aplikace nehledá projekty rekurzivně po celém disku — řešení hledá jen do omezené hloubky:

```
<kořen repozitářů>/
└── <repozitář>/
    ├── Root.sln               ← solution v kořeni repozitáře
    └── src/
        ├── Foo.slnx           ← v podsložce
        └── Bar/
            └── Bar.sln        ← nebo o úroveň níž
```

Pravidla:

- Repozitář se zobrazí, jen pokud obsahuje aspoň jedno řešení s runnable projektem.
- Řešení se hledají v kořeni repozitáře, v jeho podsložkách a v jejich podsložkách (3 úrovně). Hlouběji už ne.
- Složky začínající tečkou, `node_modules`, `bin` a `obj` se přeskakují.
- Když vedle sebe leží `Foo.sln` a `Foo.slnx`, přednost dostane `.slnx`.
- Projekt se zobrazí, jen pokud má `Properties/launchSettings.json` s aspoň jedním profilem, kde `commandName` je `Project` (nebo chybí).
- Projekt zapsaný ve víc řešeních se zobrazí jen jednou, u prvního z nich.

**Multi-target projekty:** má-li `.csproj` víc TFM, aplikace vybere jeden a přidá ho na příkazovou řádku jako `-f`. Na Windows preferuje framework s `-windows`, na macOS s `-macos`, jinak první bez pomlčky.

Projekt se nejdřív sestaví (`dotnet build`) a pak se spustí přímo sestavený apphost (`.exe` na Windows, soubor bez přípony na macOS) s proměnnými z vybraného launch profilu (`environmentVariables`, `applicationUrl` jako `ASPNETCORE_URLS`, `commandLineArgs`, `workingDirectory`). Nad aplikací tak nevisí proces `dotnet run`. Všem spouštěným procesům se nastavuje `MSBUILDDISABLENODEREUSE=1`, takže po buildu nezůstávají viset MSBuild uzly. Nepodaří-li se najít výstup, použije se `dotnet run --no-build`.

Spouštěné příkazy jsou vidět v logu:

```
> dotnet build "C:\repos\Foo\src\Foo.Api\Foo.Api.csproj" --nologo -nodeReuse:false -f net10.0
> C:\repos\Foo\src\Foo.Api\bin\Debug\net10.0\Foo.Api.exe
```

**Filtr závažnosti:** tlačítka DEBUG / INFO / WARNING / ERROR nad logem skrývají a zobrazují řádky podle úrovně. Úroveň se pozná z formátu konzolového loggeru (`info:`, `warn:`, `fail:`), Serilogu (`[INF]`, `[WRN]`), řádků začínajících `ERROR` / `WARNING` apod. a z chyb a varování MSBuildu. Řádky bez vlastní úrovně (stack trace, pokračování zprávy) přebírají úroveň předchozího řádku.

## Git panel

Tlačítko u repozitáře otevře diff panel. V rozbalovacím seznamu nahoře přepínáš mezi **Current Changes** (pracovní strom proti `HEAD`) a posledními 50 commity.

- Seznam souborů má vlastní filtr, diff má vlastní hledání s `n` / `N` navigací a počítadlem shod.
- Přepínání **inline** ↔ **side-by-side**.
- Svislý pruh vedle diffu je minimapa změn s indikací aktuálního výřezu.
- Netrackované soubory se vykreslí jako samé přidané řádky. Binární soubory se přeskočí.
- **Commit & push** provede `git add --all`, `git commit -m <zpráva>` a `git push --set-upstream origin <větev>`. Na detached HEAD operaci odmítne. Timeout je 5 minut.
- **Push** se nabízí vždy, když má lokální větev nějaký commit a repozitář má `origin` — tedy i se špinavým pracovním stromem nebo když není co odeslat (např. nová větev, která na originu ještě není). Počet čekajících commitů je na tlačítku, výsledek (`vytvořena větev` / `už je aktuální` / `odesláno`) ve stavovém řádku.
- **Fetch** (`fetch --prune origin`) jde spustit kdykoli, **Fetch & Pull** navíc udělá `pull --ff-only` a vyžaduje čistý pracovní strom. Probíhající operaci lze týmž tlačítkem zrušit.
- **Stash** uloží změny včetně netrackovaných souborů (`stash push --include-untracked`) a jako zprávu použije text z pole pro commit. Uložené stashe vybíráš v seznamu: **Obnovit** = `stash pop`, **Použít** = `stash apply`, **Zahodit** = `stash drop` (s potvrzením).

Git se volá s `GIT_OPTIONAL_LOCKS=0` a `GIT_TERMINAL_PROMPT=0`, takže neblokuje ostatní nástroje a nikdy se neptá na přihlašovací údaje v terminálu — push tedy vyžaduje nakonfigurovaný credential helper.

**Limity, aby zůstal panel svižný:** max. 500 souborů na zdroj, 4 000 řádků na diff, 400 kB na netrackovaný soubor. Překročení se v UI označí.

## Chování procesů

- Každý spuštěný projekt je potomek AppLauncheru bez vlastního okna, stdout i stderr jsou přesměrované do logu (UTF-8).
- Na Windows jsou procesy přiřazené do **job objectu** s `KILL_ON_JOB_CLOSE` — když AppLauncher spadne nebo ho ukončíš, nezůstanou viset osiřelé `dotnet` procesy. Na macOS job object není: procesy se zabijí při ⌘Q, při „Ukončit“ v horní liště i při SIGTERM/SIGINT/SIGHUP. Jejich PID se navíc zapisují do `children.json` vedle nastavení, takže po pádu nebo vynuceném ukončení AppLauncheru se osiřelé procesy ukončí při jeho dalším startu.
- **Stop** posílá kill celému stromu procesů.
- Log drží posledních **2 000 řádků**; starší se zahazují, ale číslování řádků při hledání zůstává správné.
- Stav `Starting` přejde na `Running`, jakmile se v logu objeví naslouchající URL, nejpozději po 10 sekundách.
- Windows: zavření okna aplikaci jen schová do oznamovací oblasti — **běžící projekty pokračují**. Ukončit ji úplně jde přes tray menu. Aplikace běží v jediné instanci; spuštění druhé jen aktivuje tu první.
- macOS: zavření okna (červené tlačítko nebo ⌘W) aplikaci neukončí — okno se skryje, ikona zmizí z Docku, AppLauncher zůstane jen v horní liště a **běžící projekty pokračují**. Okno vrátí „Otevřít AppLauncher“ v menu ikony v horní liště (nebo nové spuštění aplikace z Finderu či Spotlightu), kde je i počet běžících aplikací, „Zastavit vše“ a „Ukončit AppLauncher“. Úplně ji ukončí ⌘Q nebo „Ukončit“, a to včetně všech spuštěných projektů. Jedinou instanci hlídá samotný macOS.

## Nastavení

Vše se ukládá do `%AppData%\AppLauncher\state.json` (na macOS `~/Library/Application Support/AppLauncher/state.json`), tedy mimo instalační adresář — přežije aktualizaci i odinstalaci.

```json
{
  "repositoriesRoot": "C:\\Users\\me\\source\\repos",
  "lastProfiles": {
    "C:\\...\\Foo.Api.csproj": "https"
  },
  "collapsedRepositories": [
    "C:\\Users\\me\\source\\repos\\Bar"
  ]
}
```

| klíč | význam |
|---|---|
| `repositoriesRoot` | skenovaná kořenová složka |
| `lastProfiles` | naposledy použitý launch profil pro každý projekt |
| `collapsedRepositories` | sbalené repozitáře v seznamu |

## Build ze zdrojů

Potřebuješ .NET 10 SDK a MAUI workload. Projekt cílí na `net10.0-windows10.0.19041.0` při buildu na Windows a na `net10.0-maccatalyst` při buildu na macOS.

**Windows:**

```bash
dotnet workload install maui-windows
```

```bash
dotnet run --project src/AppLauncher/AppLauncher/AppLauncher.csproj -f net10.0-windows10.0.19041.0
```

**macOS** (navíc Xcode odpovídající verzi MAUI workloadu):

```bash
dotnet workload install maui
```

```bash
dotnet build src/AppLauncher/AppLauncher/AppLauncher.csproj -t:Run -f net10.0-maccatalyst
```

Při běhu z Visual Studia nebo z `dotnet run` je `UpdateManager.IsInstalled` false, takže se tlačítko aktualizace nezobrazí.

## Architektura

MVVM bez externího frameworku. Žádný DI kontejner, žádná ORM, žádné knihovny navíc — jediná runtime závislost mimo MAUI je Velopack.

```
src/AppLauncher/AppLauncher/
├── Models/          datové typy (ScanResults, LaunchProfile, GitModels, RunState)
├── Services/        práce s okolím: skener, čtečky .sln/.csproj/launchSettings,
│                    ProcessRunner + ProcessJob, GitService, DiffParser,
│                    AppStateStore, UpdateService
├── ViewModels/      MainViewModel, ProjectViewModel, RepositoryViewModel,
│                    GitDiffViewModel, UpdateViewModel
├── Views/           minimapa změn, template selektory pro diff
├── Converters/      XAML konvertory
├── Platforms/Windows/  vstupní bod, tray ikona, single-instance mutex, RichEditBox log
├── Platforms/MacCatalyst/  vstupní bod, Velopack bootstrap, PATH ze shellu,
│                    UITextView log, výběr složky
└── MainPage.xaml    celé UI
```

Výstup běžících procesů se sbírá do concurrent queue a do UI se přelévá časovačem po 200 ms, aby ukecaný log neubil UI vlákno.

## Distribuce a vydání nové verze

Postup vydání, verzování a lokální build instalátoru popisuje [RELEASE.md](RELEASE.md).

Ve zkratce: GitHub → **Actions** → workflow **release** → **Run workflow** → zadat SemVer verzi. Workflow sestaví aplikaci, vytvoří Velopack balíčky, založí tag a publikuje GitHub Release.

Nainstalovaná aplikace kontroluje aktualizace při startu a pak každých 30 minut a nabídne je tlačítkem v pravém horním rohu. Kliknutí na **Aktualizovat** stáhne balíček a rovnou restartuje — bez druhého potvrzení. Jedinou výjimkou je situace, kdy něco běží: pak se aplikace před restartem zeptá, protože ukončí všechny spuštěné projekty. Když potvrzení odmítneš, stažená aktualizace zůstane připravená a spustíš ji později tlačítkem **Restartovat**. Sama se nikdy neaplikuje.

Aktuálně běžící verze je vidět v hlavičce vedle názvu aplikace. U nainstalované verze ji hlásí Velopack, jinak se čte z `AssemblyInformationalVersion`.

## Omezení

- Windows a macOS (Mac Catalyst, zatím jen Apple Silicon). Po pádu AppLauncheru na macOS běží osiřelé procesy až do jeho dalšího spuštění.
- Detekují se jen .NET projekty (`.csproj` s launch profilem). Node, Python ani Docker Compose ne.
- Aplikace nestaví ani neobnovuje balíčky sama — `dotnet run` to udělá za ni se svými výchozími hodnotami.
- Binárka není podepsaná (Windows) ani notarizovaná (macOS).
- Bez automatizovaných testů.

## Licence

Repozitář zatím neobsahuje soubor s licencí, takže platí výchozí stav — všechna práva vyhrazena.
