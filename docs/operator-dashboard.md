# Prywatny panel operatora

Adres: https://oazabot.runasp.net/admin

Domyślnie endpoint jest niedostępny (404). Włącz go wyłącznie przez sekret środowiskowy **Dashboard__PasswordHash**: SHA-256 losowego, silnego hasła (minimum 24 znaki; zalecane 32 losowe bajty zapisane hex). Nie używaj hasła do innego serwisu, tokena Discord ani Monitoring__Key.

## HTTPS na MonsterASP

W Websites → witryna → HTTPS włącz Let's Encrypt dla domeny. Poczekaj na działające HTTPS (według dostawcy do 10 minut), sprawdź /health/live i dopiero potem włącz Force redirect to HTTPS. [Instrukcja MonsterASP](https://help.monsterasp.net/domains-https/https/lets-encrypt).

## Konfiguracja na Windows PowerShell 5.1 lub 7

```powershell
$bytes = New-Object byte[] 32
$rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
$rng.GetBytes($bytes)
$rng.Dispose()
$password = [BitConverter]::ToString($bytes).Replace("-", "")
$sha = [System.Security.Cryptography.SHA256]::Create()
$hash = [BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($password))).Replace("-", "")
$sha.Dispose()
Write-Host "HASLO DO LOGOWANIA (zapisz w menedzerze hasel):"
Write-Host $password
Write-Host "HASH DO Dashboard__PasswordHash (MonsterASP):"
Write-Host $hash
```

1. Zapisz $password w menedżerze haseł; to hasło logowania i potwierdzania operacji w panelu.
2. W MonsterASP → Scripting → Environment variables ustaw Dashboard__PasswordHash na $hash (64 znaki HEX bez spacji i cudzysłowów). Nie wklejaj tam hasła.
3. Użyj Restart application (AppPool), aby odczytać nową zmienną. Ponowny deploy nie jest konieczny.
4. Otwórz https://oazabot.runasp.net/admin i zaloguj się $password, a nie $hash. Obie wartości wyglądają podobnie i mają tę samą długość, lecz pełnią różne funkcje. Zmiana hasha unieważnia dotychczasowe sesje.
5. Jeśli nie masz oryginalnego hasła, wygeneruj nową parę i powtórz kroki 1–4; nie da się praktycznie odzyskać silnego losowego hasła z hasha.

## Diagnostyka

- ERR_CONNECTION_RESET: sprawdź certyfikat, działanie HTTPS na /health/live, logi i zasoby hostingu. Nie wyłączaj wymogu TLS w kodzie.
- 404: panel wymaga HTTPS i poprawnego Dashboard__PasswordHash. Sprawdź też restart aplikacji, wersję wdrożenia i rozpoznawanie HTTPS przez ASP.NET Core.
- „Nieprawidłowe dane logowania”: sprawdź, czy używasz oryginalnego hasła z tej samej pary co zapisany hash. Wielkość liter hasła ma znaczenie.
- 429: odczekaj po przekroczeniu limitu prób logowania.
- Instrukcja krok po kroku: [hosting i pierwsze wdrożenie](/docs/hosting). Instrukcja konfiguracji zmiennych: [MonsterASP](https://help.monsterasp.net/websites/configuration/environment-variables).

## Zakres

Panel: gotowość, stan połączenia Discord, uptime, RAM, skumulowany CPU, liczniki interakcji i opóźnienie ACK, liczby przypomnień i oczekujących DM oraz zagregowane dane modułów per serwer. Bez przeglądania treści wiadomości, notatek i prywatnych rekordów czytelników ani sekretów. Integracje i opcje można zmieniać przez /admin/integrations; /admin/privacy obsługuje potwierdzane usuwanie danych z ochroną rejestru. Aktualny przewodnik: [dokumentacja techniczna](/docs/technical). Odświeżanie ręczne. Liczniki procesu resetują się przy restarcie.

## Bezpieczeństwo i testy

HTTPS jest wymagane, sesja cookie Secure/HttpOnly/SameSite Strict wygasa po 2 godzinach, logowanie i wylogowanie mają ochronę antiforgery; limit 8 prób logowania na minutę na adres IP widoczny dla serwera oraz oddzielne limity dla uwierzytelnionego operatora: 30 odczytów i 8 zmian na minutę. Limity nie współdzielą budżetu; nie ufamy samodzielnie przesłanym nagłówkom X-Forwarded-For. Jeśli hosting przedstawia wszystkich klientów jako jeden adres proxy, logowanie będzie współdzieliło limit tego adresu; konfigurację zaufanych proxy należy potwierdzić przed zmianą. Brak rejestracji użytkowników. Jest to pojedyncze konto operatora, nie Discord OAuth ani panel dla wszystkich administratorów. Przetestuj: brak sekretu → 404; niezalogowany → login; błędne hasło → brak dostępu; logowanie → podgląd; wylogowanie → ponowny login; zmiana hash → wygaszenie sesji. Na hostingu sprawdź rozpoznawanie HTTPS. Nie wyłączaj wymogu HTTPS w celu obejścia problemu.

Panel nie jest zewnętrznym monitoringiem: gdy aplikacja nie działa, strona również może być niedostępna. /health/live i /health/ready pozostają podstawowymi endpointami. /health/metrics ma oddzielny klucz.

## Zarządzanie serwerami

[/admin/servers](https://oazabot.runasp.net/admin/servers) pokazuje zaproszone, aktywne, nieaktywne i niedostępne serwery. Aktywacja, dezaktywacja i opuszczenie wymagają potwierdzenia oraz hasła operatora. Główny serwer jest chroniony. Nieaktywny zakres nadal ma kopie i obsługę usuwania danych (również po opuszczeniu Discorda). Aktywacja wymaga PostgreSQL. [Instrukcja instalacji](/docs/installation).


### Private publication notifications
Experimental opt-in module, disabled by default; see [private newsletter design and acceptance](private-newsletter.md). No guild admin access or public commands. Production activation requires the listed acceptance checks.
