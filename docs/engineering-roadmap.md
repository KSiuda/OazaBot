# Engineering Excellence — OazaBot

Cel: doprowadzić istniejącego bota do spójnego standardu technicznego przed stabilnym wydaniem 1.0, bez przepisywania działającej aplikacji.

Obowiązują zasady z [AGENTS.md](../AGENTS.md). Zachowujemy jeden proces, jeden deployment, PostgreSQL jako produkcyjny magazyn i jawne granice serwerów.

| Etap | Zakres | Kryterium zakończenia |
| --- | --- | --- |
| 1. Code quality baseline | EditorConfig, formatowanie, analizatory, standard commitów i uczciwe raportowanie testów | Formatowanie całego kodu bez zmian zachowania; obowiązkowa bramka formatowania; brak niewyjaśnionych ostrzeżeń; odrębne testy PostgreSQL i soak |
| 2. Production hardening | Integralność rejestru usunięć, niejednoznaczne wysyłki, lifecycle interakcji, komunikaty po defer i limity operatora | Testy regresji awarii, zachowana izolacja i bezpieczne odtworzenie danych |
| 3. Modularizacja | Granice funkcji, transport Discord, hosting i infrastruktura | Mniejsze, spójne odpowiedzialności; brak zmian zachowania i schematu w PR-ach przenoszących kod |
| 4. Application layer | Typowane operacje, TimeProvider, konfiguracja Options, kontrakty magazynów | Reguły możliwe do testowania bez Discorda; jawne zależności |
| 5. Web modernization | Strona i panel operatora, wspólne layouty, typowane formularze | Zachowane URL-e, uprawnienia, CSRF, HTTPS i testy HTTP |
| 6. Testing & observability | Testy architektoniczne, pokrycie, diagnostyka, monitoring i weryfikacja wdrożenia | Udokumentowana weryfikacja regresji i pomiary na izolowanym środowisku |
| 7. Release 1.0 | Akceptacja Discord desktop/mobile, backup/restore, dokumentacja | Spełniona [checklista akceptacji](acceptance-1.0.md), decyzja operatora |

Każdy etap składa się z małych PR-ów. Nie łączymy w jednym commicie masowego formatowania, zmiany zachowania i migracji danych. Nie wymuszamy mikroserwisów, dodatkowych projektów ani bibliotek bez konkretnej potrzeby.

## Status

Zakres planowej modularizacji zakończony PR #71. Przed 1.0 nie realizujemy dalszych planowych przebudów z etapów 4–6; tylko blokery bezpieczeństwa, poprawki regresji i weryfikacja wydania. Szczegóły: [roadmapa wydania](release-roadmap.md).

- Etap 1: standard pracy, normalizacja C# i obowiązkowa bramka formatowania w CI; testy szybkie i PostgreSQL rozdzielone od soak. Egzekwujemy wykryte reguły xUnit2013/2031; dalsze analizatory i kontrola zależności pozostają częścią prac jakościowych.
- Etap 2: lifecycle serwerów i interakcji, rezerwacje przypomnień i pytania dnia, błędy interakcji, limity operatora i automatyczny warm-up po deployu są na main. Rejestr usunięć (#39) nadal wymaga przygotowania hostingu i bezpiecznego wdrożenia.
- Etap 3: wydzielamy Web/Documentation, Web/Operator i Hosting (gateway, registry, gate, startup retry), wraz z odpowiadającymi namespace. Typ agregowanych liczników operatora pozostaje przy magazynie, żeby nie uzależniać go od warstwy HTTP. Transport Discord: dispatcher, telemetria ACK i kompozycja wierszy komponentów w DiscordTransport/Interactions oraz DiscordTransport/Components (nazwa unika konfliktu z przestrzenią nazw Discord.Net). Adaptery PostgreSQL i serializacja partycji w Infrastructure/Persistence; reguły autoryzacji serwerów i fasada biblioteczki oddzielone od adapterów w osobnych plikach. Pierwszy obszar biblioteczki: import Goodreads i interakcje katalogowe w Features/Library. Integracje Google Books i Open Library mają osobne adaptery w Infrastructure/ExternalServices/Books; kontrakty katalogu, normalizacja tożsamości i parser JSON są w oddzielnych plikach. Kolejne kroki: wydzielenie logiki katalogu i biblioteczki, moduły społeczne, backupy. Bez zmian zachowania, schematu i publicznych URL-i.
- Pozostałe etapy nie są jeszcze zakończone. Zielony CI nie zastępuje testów akceptacyjnych na rzeczywistym Discordzie.
- Automatyczne wątki: dopuszczamy odpowiedzi użytkowników na skonfigurowanych kanałach tekstowych, bez zmiany konfiguracji, izolacji serwerów i sposobu tworzenia wątków. Reguła typów wiadomości ma test regresji; akceptacja na Discordzie pozostaje wymagana.
- Klub Książki: reguły cyklu życia, ankiety terminu i archiwum w Features/BookClub, publikatory w Publication, grupowanie akcji panelu w Interactions. Wspólne opcje oraz agregat stanu pozostają poza modułem; rozdzielimy je osobno bez zmiany formatu danych.
- Pytanie dnia: osobny DailyQuestionFeature z typowanymi operacjami konfiguracji i publikacji; routing oraz sprawdzanie uprawnień pozostają w CommunityFeature. Harmonogram nadal używa tego samego ticka i rezerwacji przed wysyłką.
- Przypomnienia: osobny ReminderFeature z operacjami listy, dodawania, anulowania, obsługą przycisków DM, czyszczeniem wygasłych dostarczeń i wysyłką. Zachowane granice autoryzacji i prywatności, kolejność wspólnego ticka i rezerwacja wystąpienia przed wysłaniem.
- Biblioteczka: osobny LibraryFeature przejmuje operacje na wpisach i celach oraz statystyki. ActionArgs i walidacja argumentów znajdują się przy transporcie interakcji. Granica uprawnień, transakcje per właściciel i kolejność walidacji pozostają bez zmian; typowane kontrakty operacji są osobnym etapem.
- Klub Książki: ClubScheduler przejmuje harmonogram odświeżania kart, ogłoszeń i DM; ClubNotificationRules wydziela tworzenie i rozliczanie kolejki. Ręczne i automatyczne publikacje współdzielą te same instancje publisherów. Bez zmian polityki ponawiania lub liczby workerów.
- BookClubFeature: komendy klubu, głosowania, akcje DM, zamykanie wygasłych głosowań i wspólne instancje publisherów. CommunityFeature deleguje operacje; wspólne walidatory kanałów i uprawnień pozostają przy transporcie Discord. Bez zmian identyfikatorów i polityki dostępu.
- Backupy: StorageBackupService, BackupDiagnostics i BackupFileStore w Infrastructure/Backups. Osobno testowalne zapis tymczasowy, publikacja ukończonego pliku i retencja per serwer. Kontrakt CommunityBackup, format, harmonogram, ścieżki prywatne i erasure ledger pozostają bez zmian.
- Konkursy literackie: osobny ContestWatchScheduler i ContestWatchRules (filtry, pula bazowa, nowe nabory, aktualizacja rewizji). Wspólne formatowanie DiscordText; UI i dotychczasowa polityka dostarczania pozostają bez zmian.
- Wspólne lektury i trendy czytelnicze: osobne reguły i modele projekcji w Features/CommonReadings oraz Features/ReadingTrends. Warstwa UI zachowuje dotychczasowe zgody, kontrolę dostępu i ponowną walidację po odczycie; adaptery bazy korzystają z tych samych typów.
- Bingo, wyzwania i wizytówki: oddzielne reguły i modele w Features/Bingo, Features/Challenges oraz Features/ReaderProfiles. Istniejące UI, grafiki, prywatność, limity, model stanu oraz serializacja pozostają bez zmian. Testy domenowe korzystają z nowych przestrzeni nazw.
- Czytanki, dziennik i kronika: wydzielone istniejące modele i reguły ReadingEventRules w Features/ReadingEvents. Głosowania na następną lekturę: NextReadRules i modele w Features/NextRead. Dotychczasowe warunki widoczności, rezerwacje publikacji, limity, usuwanie danych, model JSON i UI pozostają bez zmian.
- Kompozycja paneli: SocialPanelUi przejmuje współdzielone, bezstanowe renderowanie, nawigację, selektory i ACK. CommonReadingPanel oraz ReadingTrendPanel mają jawne zależności store/library; routing i zgody pozostają na dotychczasowych granicach. Jedna instancja panelu trendów per runtime zachowuje limit współbieżności.
- ReaderProfilePanel przejmuje profil, wizytówkę, ustawienia zgód i katalog. SocialInteractionAccess współdzieli dotychczasowe predykaty uprawnień, bez osłabiania ponownej walidacji po odczycie. Zmiany zgód pozostają w routingu.
- LiteraryContestPanel przejmuje listę, szczegóły, formularz i konfigurację monitoringu, wyłączenie ogłoszeń oraz tworzenie przypomnień. Wspólny walidator kanału zachowuje wymagane uprawnienia; scheduler i katalog pozostają współdzielone.
- BingoPanel przejmuje listę i szczegóły planszy, kreatory i zapis zaawansowanej planszy oraz wysyłkę grafiki. Współdzieli dotychczasowy generator i jego limity; przypisywanie książek, prosty zapis i zamykanie pozostają w autoryzowanym routingu do dalszej dekompozycji.
- ChallengePanel przejmuje listę, szczegóły, formularze i zaawansowany zapis wyzwań. ReadingTotalsCache jest jedną współdzieloną instancją na runtime serwera dla statystyk, wyzwań grupowych i kroniki; zachowane limity, TTL, invalidacja przy usuwaniu danych oraz ponowna walidacja uczestników. Wspólne parsowanie identyfikatorów w SocialInteractionArguments.
- BuddyReadPanel przejmuje listę, szczegóły, tworzenie lektury, członkostwo, postęp i tworzenie publicznych wątków. LibraryBookPicker współdzieli dotychczasowe wybieranie książek z Bingo. Zachowane blokady, kontrola dostępu, prywatność postępu i identyfikatory komponentów. Wspólne zamykanie aktywności pozostaje w routingu.
- NextReadPanel przejmuje pełną obsługę głosowań TBR: listę, tworzenie, zapis, szczegóły, głosy, zamykanie/usuwanie i rozpoczynanie zwycięskiej książki. Zachowane sprawdzanie kanału i uprawnień, prywatność wyników, ponowna walidacja w transakcjach i dotychczasowe ID komponentów. Routing potwierdzenia usunięcia pozostaje w SocialFeature.
- Domknięcie paneli społeczności: ReadingSessionPanel, ReadingJournalPanel i ReadingChroniclePanel przejmują obsługę czytanek, dziennika i kroniki; współdzielone predykaty widoczności i cache zachowują dotychczasowy zakres. Bingo, wyzwania i Buddy Read przejmują pozostałe operacje zapisu i zamknięcia; router zachowuje autoryzację, ACK, nawigację oraz potwierdzenia. Testy architektoniczne zabezpieczają kompozycję i brak zależności paneli od routera. Dalsze wydzielanie kodu tylko w odpowiedzi na rzeczywistą potrzebę; priorytetem pozostaje stabilizacja 1.0.


### Private publication notifications
Experimental opt-in module, disabled by default; see [private newsletter design and acceptance](private-newsletter.md). No guild admin access or public commands. Production activation requires the listed acceptance checks.
