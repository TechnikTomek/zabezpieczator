# Zabezpieczator

Program dla Windows dla **Szkoły Podstawowej Nr 6 im. Michała Elwiro Andriollego**. Chroni wybrane foldery i pliki w środku przed usunięciem. Usunąć je może tylko konto administratora.

Strona: https://techniktomek.github.io/zabezpieczator/

- Pobierz: [`Zabezpieczator-Setup.exe`](Zabezpieczator-Setup.exe) – instalator (Windows 10/11, .NET Framework 4.8)
- Kod źródłowy: [`src/`](src)

## Budowanie

```bash
cd src
dotnet build -c Release
```

Plik wynikowy: `src/bin/Release/net48/Zabezpieczator.exe`.

Instalator (NSIS 3):

```bash
cd instalator
makensis Zabezpieczator.nsi
```

