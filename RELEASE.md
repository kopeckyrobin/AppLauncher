# Distribuce a aktualizace

AppLauncher se distribuuje přes [Velopack](https://velopack.io) pro Windows i macOS.
Na Windows je instalátor per-user (`%LocalAppData%\AppLauncher`) a nevyžaduje administrátorská
práva, na macOS je to `.pkg`, který nainstaluje `AppLauncher.app`. Obě verze se samy
aktualizují z GitHub Releases, každá ze svého kanálu (`win` / `osx`).

## Vydání nové verze

1. Nahrát změny do větve `main`.
2. GitHub → **Actions** → workflow **release** → **Run workflow**.
3. Do pole `version` zadat verzi v SemVer, například `1.0.1`, a potvrdit.

Workflow ověří verzi, sestaví Windows aplikaci, vytvoří balíčky, založí tag `v1.0.1`
a publikuje GitHub Release. Hned potom job `release-macos` na macOS runneru sestaví
Mac Catalyst aplikaci a přes `vpk upload github --merge` do stejného release přidá
osx balíčky. Trvá to zhruba 10–15 minut.

Release se nevytváří ručně přes web — vytvoří ho workflow. Pokud tag pro danou verzi už
existuje, workflow skončí chybou.

### Doplnění macOS balíčků do vydaného release

Když Windows část proběhne a macOS job selže, tag a release už existují a stejnou verzi nejde
vydat znovu. Workflow se pak spustí s tou samou verzí a zaškrtnutou volbou **macos_only**:
Windows job se přeskočí a macOS balíčky se sestaví z commitu tagu a přidají do existujícího
release.

macOS job vybírá Xcode podle nainstalovaného MacCatalyst workloadu (pack `26.0.x` vyžaduje
Xcode 26.0). Když odpovídající Xcode na runneru není, staví s `ValidateXcodeVersion=false`
a v logu je varování.

## Verzování

Verze je SemVer a zadává se při spuštění workflow. Hodnota `ApplicationDisplayVersion`
v `.csproj` slouží jen pro lokální buildy.

Verze s pomlčkou (`1.1.0-beta.1`) se označí jako pre-release. Aplikace pre-release verze
nenabízí, protože `GithubSource` je v `UpdateService` nastavený s `prerelease: false`.

## Výstupy release

| soubor | účel |
|---|---|
| `AppLauncher-win-Setup.exe` | instalátor pro koncové uživatele |
| `AppLauncher-<verze>-full.nupkg` | plný balík pro updater |
| `AppLauncher-<verze>-delta.nupkg` | rozdílový balík, od druhé verze |
| `releases.win.json` | feed, který čte aplikace |
| `AppLauncher-win-Portable.zip` | verze bez instalace a bez aktualizací |
| `AppLauncher-osx-Setup.pkg` | instalátor pro macOS (jen pro aktuálního uživatele, `~/Applications`) |
| `AppLauncher-<verze>-osx-full.nupkg` | plný balík pro updater na macOS |
| `releases.osx.json` | feed, který čte macOS aplikace |
| `AppLauncher-osx-Portable.zip` | `AppLauncher.app` bez instalátoru |

## Lokální build instalátoru

```
dotnet tool install -g vpk --version 1.2.0
```

```
dotnet publish src/AppLauncher/AppLauncher/AppLauncher.csproj -c Release -f net10.0-windows10.0.19041.0 -r win-x64 -p:ApplicationDisplayVersion=1.0.1 -o publish
```

```
vpk pack -u AppLauncher -v 1.0.1 -p publish -e AppLauncher.exe --packTitle AppLauncher -o releases
```

Ve složce `releases` vznikne `AppLauncher-win-Setup.exe` a doprovodné balíčky. Aby se
vygenerovala delta, musí ve složce být i předchozí verze — stáhne je
`vpk download github --repoUrl https://github.com/kopeckyrobin/AppLauncher --token <PAT> -o releases`.

## Lokální build pro macOS

Potřebuješ Xcode, `dotnet workload install maui` a `vpk`. Publikace Mac Catalyst aplikace
vytvoří `.app` bundle přímo v `bin` (parametr `-o` nepoužívej, bundle by se rozbil):

```
dotnet publish src/AppLauncher/AppLauncher/AppLauncher.csproj -c Release -f net10.0-maccatalyst -r maccatalyst-arm64 -p:ApplicationDisplayVersion=1.0.1
```

```
vpk pack -u AppLauncher -v 1.0.1 -r osx-arm64 -p src/AppLauncher/AppLauncher/bin/Release/net10.0-maccatalyst/maccatalyst-arm64/AppLauncher.app -e AppLauncher --packTitle AppLauncher --signAppIdentity "-" --signEntitlements src/AppLauncher/AppLauncher/Platforms/MacCatalyst/AppLauncher.entitlements -o releases
```

```
scripts/macos-pkg-user-only.sh releases/AppLauncher-osx-Setup.pkg
```

`vpk pack` pro macOS musí běžet na macOS (používá `codesign`, `pkgbuild`, `productbuild`)
a pro delta balíčky potřebuje `zstd` (`brew install zstd`).

- **Podpis:** `vpk` do bundlu přidává `UpdateMac` a `sq.version` až po buildu. Bez
  `--signAppIdentity` by tak zůstal neplatný podpis a stažený Portable.zip by macOS odmítl
  jako „poškozený“. `--signAppIdentity "-"` znamená ad-hoc podpis s hardened runtime;
  entitlements (`allow-jit`) potřebuje Mono runtime. S certifikátem Developer ID sem patří jeho
  název a přidá se `--signInstallIdentity` a `--notaryProfile`.
- **Instalace jen pro uživatele:** Velopack `.pkg` jinak nabízí i instalaci do `/Applications`,
  kde bundle patří rootovi a aplikace by se bez hesla nemohla aktualizovat. Skript
  `macos-pkg-user-only.sh` tuhle volbu z instalátoru odebere.
- **Aktualizace:** aplikace je hledá v `releases.osx.json` posledního GitHub Release. Dokud
  nevyjde release s macOS balíčky, macOS verze žádnou aktualizaci nenajde.

Velopack 1.2.0 rozpoznává macOS přes `RuntimeInformation.IsOSPlatform(OSPlatform.OSX)`,
což v Mac Catalyst runtime vrací false. `Platforms/MacCatalyst/VelopackBootstrap.cs` proto
před `VelopackApp.Build().Run()` přepne `VelopackRuntimeInfo.SystemOs` na OSX. Při
upgradu Velopacku ověř, že to pořád platí (log `~/Library/Logs/velopack_AppLauncher.log`
má obsahovat `Initialised OsxVelopackLocator`).

## Feed aktualizací

URL repozitáře se do binárky vkládá při buildu přes MSBuild property `UpdateFeedUrl`
a čte se za běhu z `AssemblyMetadataAttribute`. CI ji nastavuje automaticky na
`https://github.com/<owner>/<repo>`, výchozí hodnota v `.csproj` platí jen pro lokální
buildy.

## Poznámky

- Aplikace není podepsaná, takže SmartScreen při první instalaci zobrazí varování
  („Více informací" → „Přesto spustit"). Na macOS Gatekeeper `.pkg` zablokuje — povolit
  v Nastavení systému → Soukromí a zabezpečení → „Přesto otevřít" (pravé tlačítko → Otevřít
  od macOS 15 nefunguje).
- Aktualizace se neaplikuje sama — uživatel ji spustí tlačítkem v pravém horním rohu.
  Před restartem se ukončí všechny běžící spuštěné projekty.
- Tlačítko aktualizace se zobrazí jen v nainstalované verzi. Při běhu z Visual Studia je
  `UpdateManager.IsInstalled` false a kontrola se přeskočí.
- Nastavení se ukládá do `%AppData%\AppLauncher\state.json` (macOS:
  `~/Library/Application Support/AppLauncher/state.json`), tedy mimo instalační
  adresář, a přežije aktualizaci i odinstalaci.
