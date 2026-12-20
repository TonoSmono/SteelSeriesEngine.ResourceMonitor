# SteelSeriesEngine.ResourceMonitor

Aplikacja desktopowa **.NET 10 (WPF)** z działaniem w zasobniku systemowym (System Tray), monitorująca parametry komputera i wyświetlająca je na ekranie OLED urządzeń SteelSeries (domyślnie **Apex Pro `128×40`**) za pośrednictwem API SteelSeries GG (GameSense).

## Możliwości

- **Pełny edytor graficzny z podglądem OLED 1:1 na żywo**: każda zmiana układu, parametru lub stylu od razu aktualizuje podgląd w aplikacji i wyświetlacz klawiatury.
- **Dowolna liczba rotujących ekranów**: dodawanie, duplikowanie, włączanie/wyłączanie, zmiana kolejności, indywidualny czas wyświetlania dla każdego ekranu (lub globalny interwał), pauza i przypięcie edytowanego ekranu.
- **6 ostrych szablonów bitmapowych OLED (`image-data-128x40`)**:
  - `2 linie (Klasyczny)` — z opcjonalnymi paskami postępu i parą parametrów w linii
  - `3 linie (Kompaktowy)`
  - `Siatka 2×2` — 4 kafelki jednocześnie
  - `Paski postępu` — do 3 graficznych pasków
  - `Wykres historii (Sparkline)` — wypełniony obszar, linia lub słupki (ostatnie ~60 próbek)
  - `Duża wartość / Zegar (Hero)`
- **Rozszerzone źródła danych (`LibreHardwareMonitorLib`)**:
  - CPU (obciążenie, temperatura, taktowanie, moc)
  - GPU NVIDIA / AMD / Intel (obciążenie, temperatura rdzenia i HotSpot, VRAM, moc, wentylator)
  - Pamięć RAM (%, GB, użyte/całkowite)
  - Sieć (Download / Upload z wyborem karty i jednostek `MB/s` lub `Mbps`)
  - Dyski (temperatura, aktywność, wolne miejsce)
  - Płyta główna / wentylatory (RPM), Zegar/Data, Bateria
  - **Własny sensor (LHM)** — wybór dowolnego fizycznego czujnika z Inspektora Sensorów
- **Alerty temperaturowe**: konfigurowalne progi CPU i GPU (°C), automatyczne przełączenie na ekran alarmowy, opcjonalna migająca inwersja na OLED oraz przycisk testu alertu.
- **Ochrona OLED i ergonomia**: Pixel Shift (±1 px), tryb tekstowy jako fallback, wsparcie innych rozdzielczości OLED (`128×48`, `128×52`, `128×36`), minimalizacja do zasobnika systemowego, autostart z Windows, eksport/import JSON oraz gotowe presety.
- **Normalny start bez wymuszania UAC**: przy braku uprawnień Administratora aplikacja wyświetla czytelny baner z przyciskiem „Uruchom ponownie jako Administrator”.

## Wymagania

- Windows 10 / 11
- [.NET 10.0 Desktop Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) (lub publikacja self-contained)
- [SteelSeries GG](https://steelseries.com/gg) uruchomiony w tle z podłączonym urządzeniem OLED (np. Apex Pro)

## Struktura projektu

- `src/SteelSeriesEngine.ResourceMonitor.Core` — logika monitorowania sprzętu (`LibreHardwareMonitorLib 0.9.6`), silnik pikselowy 1-bitowy OLED, klient GameSense HTTP API, scheduler ekranów i konfiguracja JSON.
- `src/SteelSeriesEngine.ResourceMonitor.App` — aplikacja desktopowa WPF (.NET 10) z ciemnym motywem, podglądem na żywo, wektorową ikoną i obsługą zasobnika systemowego.
- `tests/SteelSeriesEngine.ResourceMonitor.Tests` — testy jednostkowe, systemowe E2E i integracyjne (`xUnit`).

## Uruchamianie i budowanie

```powershell
# Budowanie i uruchomienie testów (bez wysyłania na żywą klawiaturę)
dotnet test SteelSeriesEngine.ResourceMonitor.sln --filter "Category!=RealHardware"

# Uruchomienie aplikacji GUI
dotnet run --project src/SteelSeriesEngine.ResourceMonitor.App/SteelSeriesEngine.ResourceMonitor.App.csproj
```

Konfiguracja jest automatycznie zapisywana w `%AppData%\SteelSeriesEngine.ResourceMonitor\config.json`.

## Bezpieczeństwo i antywirus (Windows Defender)

Wcześniejsza wersja `v0.0.1` korzystała ze starszego `LibreHardwareMonitorLib 0.9.4`, który zawierał sterownik `WinRing0` (oznaczany przez Microsoft Defender jako `VulnerableDriver:WinNT/Winring0` / `Trojan:Win32/Vigorf.A`). Od wersji **1.0.0** projekt korzysta z **`LibreHardwareMonitorLib 0.9.6`** (bez podatnego sterownika `WinRing0`, z obsługą podpisanego sterownika PawnIO dla pełnych odczytów temperatur CPU). Kod źródłowy jest w 100% otwarty, a wydania budowane są automatycznie przez GitHub Actions.

## Licencja

MIT — szczegóły w pliku [LICENSE.txt](LICENSE.txt).
