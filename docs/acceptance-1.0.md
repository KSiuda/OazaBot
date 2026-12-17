# OazaBot 1.0 — testy akceptacyjne

Status: do wykonania na rzeczywistym serwerze testowym. Zaliczone CI nie zastępuje testu Discorda ani wdrożenia.
Zapisuj datę, wersję/commit, konto testowe i rolę, oczekiwany/rzeczywisty rezultat i link do zgłoszenia. Nie używaj rzeczywistych prywatnych danych.

## Warunki rozpoczęcia
- [ ] Osobny serwer testowy, dwa zwykłe konta, organizator, administrator, kanały widoczne i ukryte.
- [ ] Potwierdzone wdrożenie wskazanego SHA (build i deploy zakończone sukcesem), zdrowie aplikacji i połączenie z Discordem, prawidłowe komendy.
- [ ] HTTPS aktywne dla domeny, /health/live i /docs odpowiadają przez HTTPS, przekierowanie HTTP → HTTPS zweryfikowane, jeśli włączone.
- [ ] Panel operatora: logowanie oryginalnym hasłem z pary hasło/hash, a nie hashem; rotacja i wygaśnięcie sesji sprawdzone na środowisku testowym.
- [ ] Backup i próba odtworzenia na odizolowanym środowisku; niezależny trwały rejestr usuwania danych przed aktywacją kasowania.

## Menu i nawigacja
- [ ] Telefon i desktop: /oaza, pomoc, zamykanie i powroty w każdym podpanelu; brak pustych menu, obciętych akcji i błędów Discorda.
- [ ] Wszystkie 31 opcji, 18 integracji, role i typy kanałów; włączanie/wyłączanie pojedynczo, stare kontrolki po zmianie.
- [ ] Administracja, przypomnienia grupowe, organizator klubu bez dostępu do ogólnej administracji.

## Scenariusze
- [ ] Biblioteczka: wyszukiwanie, import, TBR, zmiana statusu, kalendarz, edycja, usunięcie.
- [ ] Profil: prywatny/publiczny, osobne zgody, katalog, wspólne lektury, cofnięcie zgody i utrata roli podczas odczytu.
- [ ] Connected Books: własny/cudzy post, dostępne/ukryte forum, podmiana powiązania, karta, TBR, odzyskanie po błędzie.
- [ ] Klub: propozycje, głosy, wyniki, terminy, wydarzenie, karta i archiwum, odzyskanie publikacji; test wyłączonych opcji.
- [ ] Bingo: 3×3/5×5, szablon, duplikaty, daty, SVG z okładkami i bez; wyzwania: wszystkie kryteria, prywatne i grupowe.
- [ ] Pick My Next Read: własny TBR, 2–5 tytułów, głos/zmiana/wycofanie, remis, wyniki po zakończeniu, świadomy start lektury.
- [ ] Czytanki: uprawnienia obu kanałów, zapis/odwołanie, restart, opóźnienie i utrata dostępu przed DM.
- [ ] Dziennik: podgląd, potwierdzenie, brak notatek/ocen, powtórne kliknięcie, niedostępny kanał i niejednoznaczny błąd wysyłki.
- [ ] Kronika/statystyki: 0–4 i 5+ uczestników, zgody, utrata roli, wyłączone źródło, brak danych.
- [ ] Przypomnienia: normalne i cykliczne, DM, odłożenie, próby ponowienia, restart.
- [ ] Automatyczne wątki i pytanie dnia: tylko skonfigurowane kanały, brak duplikatów, uprawnienia.
- [ ] Automatyczne wątki: zwykła wiadomość i odpowiedź użytkownika na włączonym kanale otrzymują osobne wątki; wiadomości w wątkach, wiadomości botów, webhooków, systemowe oraz wiadomości na wyłączonym kanale nie tworzą wątków.

## Prywatność i awarie
- [ ] Eksport własny, selektywne i pełne usunięcie, stary panel po usunięciu, konto innej osoby, restart i odtworzenie.
- [ ] Brak wycieku pomiędzy serwerami, brak dostępu przez stary custom ID, brak publicznych pingów.
- [ ] PostgreSQL i awaria Discord API: ograniczone ponowienia, rezerwacje publikacji, brak duplikatów; monitorowanie logów bez prywatnych danych.

## Dokumentacja
- [ ] Sprawdź każdy przewodnik z aktualnym UI, poprawność linków i ekranów na telefonie, kompletność referencji komend i zależności oraz identyfikator kompilacji w stopce.
- [ ] Zrzuty rzeczywistych ekranów pozostają osobnym zadaniem; makiety są jawnie oznaczone.

## Wyjście
- [ ] Brak otwartych błędów blokujących, CI zielone, deployment sprawdzony.
- [ ] Dokumentacja PL i rzeczywiste zrzuty, finalna lista zmian, RC i decyzja o wydaniu.

## Dodatkowe regresje UX / zapis
- [ ] Wyłącz Biblioteczkę, pozostaw Losuj z TBR, Buddy Read i Bingo: stare selektory i inne operacje zależnych modułów są blokowane, dane grup/plansz pozostają zachowane; po ponownym włączeniu są dostępne zgodnie z rolami.
- [ ] Zmiana zgody pozostawia panel widoczności; Wstecz prowadzi do wizytówki, jeśli jest włączona.
- [ ] Z podmenu aktywności wróć z Bingo, Buddy Read i Wyzwań; przełącz nową nawigację na starą.
- [ ] Zmieniaj profil przy dużej liczbie głosów TBR; sprawdź zapis zmienionych partycji i restart.
- [ ] Po błędzie formularza sprawdź, że odpowiedź jest prywatna, a panel nadal dostępny.

## Modułowość i komendy
- [ ] Wyłącz wszystkie dziesięć modułów i niezależne opcje społeczne, pozostaw AutoThreads: konto zwykłe nie widzi /oaza, /pomoc, /spolecznosc ani komend modułów; prywatność i eksport pozostają dostępne.
- [ ] Włącz Biblioteczkę dla roli A, Buddy Read dla B: A lub B osobno nie daje dostępu do Buddy Read; A+B daje. Wyłącz Biblioteczkę i sprawdź stare kontrolki, ponownie włącz — dane i reguły zachowane.
- [ ] Zmień tryb na Tylko administracja; sprawdź domyślną widoczność komendy, synchronizację bez restartu i ręczne natywne override Discorda. Po ponownym włączeniu sprawdź ewentualnie odtworzone ID komendy.
- [ ] Wyłącz kartę miesiąca przy włączonym odświeżaniu, usuń mapowanie kanału Czytanek: konfiguracja pozostaje, stan wskazuje brak wymagań.
- [ ] Wycofaj zgodę i wyeksportuj dane mimo wyłączonych modułów; sprawdź menu i stare przyciski.

## Autoryzacja i cykl życia serwerów
- [ ] Zaproś bota na drugi testowy serwer: przed autoryzacją nie tworzy wątków, nie rejestruje komend, nie przetwarza zwykłych interakcji i nie inicjuje zakresu danych.
- [ ] Operator aktywuje z /admin/servers bez restartu. Weryfikuj gotowość, osobne role, biblioteczki, przypomnienia, wątki oraz prawidłowe DM na obu serwerach.
- [ ] Dezaktywuj podczas przetwarzania: brak nowych operacji, zatrzymanie pracowników; istniejące działania mogą dobiec końca. Komendy pozostają wyłącznie prywatnościowe. Sprawdź eksport i potwierdzane usuwanie oraz backup zakresu.
- [ ] Wznów: dane, ustawienia i autoryzacja zachowane; brak podwójnych workerów i starych zakolejkowanych wątków. Restart aplikacji nie reaktywuje dezaktywowanych ID z pierwotnej zmiennej.
- [ ] Główny serwer nie może zostać zdezaktywowany/opuszczony; opuszczenie dodatkowego wymaga zatrzymania. Ponowne zaproszenie nie aktywuje go bez zgody. Testuj błędne hasło, CSRF, brak połączenia i limit aktywnych.

## Akceptacja prywatności na produkcji

- [ ] Przeprowadź scenariusz na dwóch syntetycznych kontach i izolowanym serwerze zgodnie z docs/privacy-production-acceptance.md. Potwierdź eksport, selektywne i pełne usunięcie, obsługę byłego członka oraz izolację serwerów.
- [ ] Odtwórz oczyszczoną kopię w izolowanym środowisku. Potwierdź szyfrowanie infrastruktury lub bezpieczną alternatywę, zanim zadeklarujesz zgodność z wymaganiami Discorda.
