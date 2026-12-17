# Przewodnik administratora i organizatora

OazaBot uzupełnia istniejące kanały i aktywności, nie wymaga przebudowy serwera. Wszystkie zwykłe ustawienia swojego serwera znajdziesz na Discordzie w /administracja. Najpierw przetestuj nowe funkcje na zwykłym koncie. Strona operatora /admin to osobne, chronione narzędzie techniczne; nie potrzebujesz do niej dostępu.

Zobacz także [gotowe konfiguracje](/docs/recipes), [komendy](/docs/commands) i [automatyzacje](/docs/automation).

## Instalacja na nowym serwerze

Zobacz [instrukcję instalacji](/docs/installation). Zaproś istniejącego bota i poproś operatora o autoryzację w panelu WWW. Po aktywacji skonfiguruj /administracja. Nie potrzebujesz tokena ani dostępu do hostingu.

## Role i dostęp

1. Otwórz /administracja → Role i uprawnienia lub /uprawnienia. Wymagane jest Zarządzanie serwerem (Manage Server).
2. Dla każdego z dziesięciu modułów wybierz Tylko administracja (domyślnie), Wszyscy, Wybrane role (wystarczy jedna z maks. 25) lub Wyłączone dla wszystkich (również adminów).
3. Klub książki nie obsługuje trybu Wszyscy. Przypisz właściwe role klubowe w regule dostępu; samo wskazanie roli w Integracjach nie przyznaje dostępu.
4. Przypisana rola organizatora pozwala zarządzać wybranymi operacjami klubu, jeśli ma dostęp do modułu. Nie daje prawa do ogólnej administracji ani wszystkich publicznych publikacji.
5. Testuj z perspektywy zwykłego czytelnika, organizatora i administratora. Starsze kontrolki muszą respektować aktualne reguły.

Buddy Read, Bingo, Wyzwania i Losuj z TBR wymagają również Biblioteczki. Użytkownik musi spełniać oba zestawy reguł; role mogą być różne. Wyłączenie Biblioteczki blokuje te moduły także administratorowi, bez zmieniania ich ustawień lub usuwania danych. Panel pokazuje dostęp skonfigurowany, efektywny i wymagania.

Komendy modułów całkowicie niedostępnych nie są rejestrowane. Jeśli wszystkie funkcje czytelnicze są wyłączone i nie ma aktywnych niezależnych sekcji, /oaza, /pomoc i /spolecznosc znikają. /administracja, /autothread, /uprawnienia i /pytaniednia pozostają administracyjne; /prywatnosc i /moje-dane pozostają dla wszystkich. Lista komend jest synchronizowana przy zmianie planu co około 15 sekund (Discord może odświeżać klienta później). Komendy tylko dla administracji używają Manage Server. Własne role nie mogą być automatycznie odwzorowane przez sam token bota: ustaw widoczność w Integracjach Discorda ręcznie, a bot zawsze weryfikuje dostęp podczas wykonania. Usunięcie komendy i ponowne utworzenie może wymagać ponownego ustawienia jej natywnych uprawnień.

## Integracje z istniejącymi kanałami

W /administracja → Integracje wybierz właściwy slot i istniejący kanał lub rolę. Bot sprawdza typ i podstawowe uprawnienia. Nie tworzy kanałów ani nie publikuje przy samym przypisaniu.

- Tekstowe: ogłoszenia klubu, książka miesiąca, archiwum, dyskusje klubu, konkursy, dziennik, pytanie dnia, Pick My Next Read, ogłoszenia Czytanek i rozmowy Czytanek.
- Fora: Buddy Read, recenzje, dyskusje o książkach, wyzwania i TBR.
- Głosowy: spotkania klubu.
- Role: uczestnik i organizator klubu.

Nie nadawaj botowi Administrator. Dobieraj View Channel, Read Message History, Send Messages, Embed Links, Create Public Threads, Send Messages in Threads i Create Events wyłącznie tam, gdzie dana funkcja tego wymaga. Publikacje mają odbiorców wynikających z uprawnień kanału Discorda. Ograniczenie menu bota nie ukryje wiadomości już opublikowanej.

## Opcjonalne funkcje

W Integracje → Opcjonalne funkcje wybierz jedną z sześciu kategorii. Ustawienia są niezależne, a nowe funkcje domyślnie wyłączone. Dotychczasowa subskrypcja klubowych DM jest domyślnie dostępna; limit propozycji to 5 na osobę, a przypomnienie spotkania ma domyślnie 0 minut (wyłączone). Zmiana przełącznika nie usuwa danych i nie wysyła pierwszej karty.

<!-- preview:settings -->

Panel pokazuje także stan zablokowany lub niekompletny na podstawie wymaganych modułów, opcji i kanałów. Skonfigurowane nie oznacza, że istnieje już konkretna lektura, wydarzenie, powiązany post czy zgoda. Pełny aktualny wykaz przełączników, wartości domyślnych, wymagań i integracji znajduje się w [referencji ustawień](/docs/settings). Jest generowany z kodu aplikacji.

### Przykładowe konfiguracje

- Minimum: włącz zwykłym czytelnikom Biblioteczkę i Przypomnienia. Włącz automatyczne wątki tylko w wybranych kanałach. Nie musisz używać żadnej nowej integracji.
- Klub: przypisz role dostępu, organizatora, kanały klubu i głosowy. Ustaw limit propozycji 1, ewentualną przerwę dla poprzedniego zwycięzcy, ankietę terminów i archiwum. Włącz kartę książki miesiąca, dopiero gdy chcesz ją ręcznie opublikować.
- Rozbudowana Oaza: do powyższych dodaj mapowanie istniejących forów, odkrywanie dyskusji, katalog i wizytówki oraz wybrane moduły Wydarzenia czytelnicze. Udostępnij je etapami. Zgody użytkowników pozostają dobrowolne.

## Pełny cykl klubu

1. Zbieranie propozycji: rozpocznij rundę, określ zasady i limit. Przerwa dla poprzedniego zwycięzcy dotyczy autora poprzedniej wybranej książki. Maksymalnie 30 propozycji w rundzie, nawet przy wyłączonym limicie osobistym.
2. Otwórz głosowanie z terminem. Opcjonalnie opublikuj kartę kandydatów i ustaw widoczność wyników. Uczestnicy mogą oddać jeden zmienialny głos. Bot nie śledzi obecności ani nie sprawdza ręcznie listy przeczytanych książek.
3. Zamknij rundę, sprawdź wyniki i świadomie wybierz lekturę. Nowa runda nie usuwa poprzedniej aktualnej książki.
4. Ustal termin spotkania: opcjonalna ankieta 2–10 przyszłych terminów, wielokrotny wybór uczestników, ostateczny termin wskazuje organizator. Możesz utworzyć natywne wydarzenie w przypisanym kanale głosowym po włączeniu funkcji i zapewnieniu uprawnień.
5. Karta miesiąca, ogłoszenia i przypomnienia mają oddzielne opcje. Pierwszą kartę i ogłoszenie publikuj świadomie; automatyczne odświeżanie dotyczy istniejącej karty bota, nie tworzy nowych. Przypomnienie spotkania wymaga skonfigurowanego wydarzenia i kanału.
6. Archiwum: włącz widok, opcjonalne automatyczne zachowanie poprzedniej lektury, import istniejących pozycji i ręczną publikację kart archiwalnych. Usunięcie wpisu archiwum nie usuwa wiadomości Discorda.

## Powiązane książki (Connected Books)

Przypisz fora, włącz odpowiednie opcje. Administrator może jawnie powiązać post z książką lub usunąć powiązanie w Integracjach. Autor własnego postu może to zrobić sam, jeśli włączono tę funkcję. Dopasowanie różnych ISBN według znormalizowanego tytułu/autora jest opcjonalne i heurystyczne. Karta książki wewnątrz postu jest publikowana tylko na żądanie, po kontroli autora, kanału i uprawnień. Odłączenie nie usuwa starej karty; jej nieaktualny przycisk nie powinien działać.

W razie niejednoznacznego wysłania karty nie próbuj w ciemno tworzyć kolejnej. Integracje → Odzyskaj kartę postu pozwala odzyskać rezerwację przez rzeczywiste ID pasującej wiadomości bota. USUŃ zwalnia rezerwację dopiero po ręcznym sprawdzeniu, że nie wysłano wiadomości. Analogiczne procedury odzyskiwania istnieją dla kart i ogłoszeń klubu.

## Reading Events

- Bingo: /bingo → Nowa plansza lub Szablony i własny okres. Wybierz 9 lub 25 unikatowych kategorii, daty i motyw. Nie zmieniaj kryteriów w trakcie rywalizacji poprzez tworzenie mylących duplikatów. Zamknij planszę po zakończeniu.
- Wyzwania: uczestnicy tworzą własne lub grupowe cele; zaawansowane kryteria autorów i dni ukończenia są osobiste. Nie używaj danych wyzwania do oceny aktywności poszczególnych osób.
- Pick My Next Read: przypisz istniejący kanał tekstowy i włącz opcję; głosowania 48 h odbywają się w panelu, bez automatycznych wiadomości.
- Czytanki: przypisz oba kanały, włącz moduł, otwórz Wydarzenia czytelnicze → Czytanki → Dodaj termin. Podaj datę i offset, np. 2027-01-15 19:00 +01:00 (zimowy czas polski). Odwołanie/usunięcie usuwa oczekujące przypomnienia. Po wyłączeniu, zmianie mapowania lub odebraniu dostępu nieaktualne DM są blokowane; rozpoczętego już wysyłania nie zawsze da się wycofać.
- Dziennik: przypisz kanał tekstowy i włącz opcję. Publikacje wymagają potwierdzenia użytkownika i uprawnień do wysyłania. Niejednoznaczna awaria blokuje powtórzenie; sprawdź kanał i zgłoś operatorowi, nie usuwaj danych tylko po to, by odblokować ponowienie.
- Kronika: włącz, jeśli chcesz udostępnić miesięczne podsumowania w panelu. Nie jest to automatyczny newsletter ani monitor obecności.

## Automatyzacje

Automatyczne wątki: /administracja → Automatyczne wątki lub /autothread. Wybierz kanał, włącz, ustaw nazwę, powitanie i archiwizację (60, 1440, 4320, 10080 minut). Szablony mogą używać {user} oraz {channel}. Bot tworzy wątki zarówno pod zwykłymi wiadomościami użytkowników, jak i pod ich odpowiedziami na kanale. Pomija wiadomości botów, webhooki, wiadomości systemowe i wiadomości wewnątrz wątku.

Pytanie dnia: dodaj pulę pytań, ustaw kanał i godzinę, sprawdź publikację; wyłącz harmonogram, gdy niepotrzebny.

Przypomnienia grupowe: /administracja → Przypomnienia grupowe, wybierz kanał, treść, termin i cykl. Nie dają prawa do przeglądania cudzych prywatnych przypomnień.

Konkursy: /konkursy, ustaw kanał i filtr powiadomień. Bot informuje o nowych otwartych naborach, nie odtwarza całej listy. Zawsze odsyłaj do regulaminu organizatora.

## Weryfikacja przed udostępnieniem

Użyj [checklisty testów akceptacyjnych](/docs/acceptance). Testuj na telefonie i desktopie, z rolami i ukrytymi kanałami, po restarcie i zmianie uprawnień. Nie wymuszaj zgód na profil ani statystyki. Operator potwierdza kopie i rejestr usunięć przed włączeniem kasowania danych. Historia zmian konfiguracji nie jest pełnym, niezmiennym audytem Discorda.

W przypadku incydentu wyłącz tylko dotkniętą funkcję, zabezpiecz logi bez danych osobowych i zgłoś operatorowi wersję, czas oraz czynność. Nie kasuj w ciemno rezerwacji ani nie przywracaj starej kopii produkcji.
