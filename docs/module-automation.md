# Automatyczne wątki i automatyzacje

Konfiguruj wątki, pytanie dnia i przypomnienia grupowe.

## Wymagania

Manage Server; uprawnienia bota na wybranych kanałach. Przypomnienia grupowe wymagają także włączonego modułu Przypomnienia.

## Komendy

/administracja, /autothread, /pytaniednia.

## Jak korzystać

1. Otwórz /administracja → Automatyczne wątki.
2. Wybierz testowy kanał tekstowy i włącz obsługę.
3. Ustaw nazwę, powitanie i czas archiwizacji.
4. Wyślij zwykłą wiadomość z konta użytkownika, sprawdź wątek i powitanie.
5. Odpowiedz na wiadomość bezpośrednio na kanale: pod odpowiedzią powinien powstać osobny wątek.
6. Wyślij wiadomość lub odpowiedź wewnątrz wątku: kolejny wątek nie powinien powstać.

Automatyczne wątki: /administracja → Automatyczne wątki lub /autothread. Wybierz kanał, włącz, ustaw nazwę, powitanie i archiwizację (60, 1440, 4320, 10080 minut). Szablony mogą używać {user} oraz {channel}. Bot tworzy wątki zarówno pod zwykłymi wiadomościami użytkowników, jak i pod ich odpowiedziami na kanale. Pomija wiadomości botów, webhooki, wiadomości systemowe i wiadomości wewnątrz wątku.

Pytanie dnia: dodaj pulę pytań, ustaw kanał i godzinę, sprawdź publikację; wyłącz harmonogram, gdy niepotrzebny. Ręczne „Opublikuj teraz” zalicza publikację na bieżący dzień i zapobiega automatycznej wysyłce tego dnia. Nadal możesz świadomie opublikować kolejne pytanie. Przy komunikacie o niepotwierdzonej wysyłce najpierw sprawdź kanał.

Przypomnienia grupowe: /administracja → Przypomnienia grupowe, wybierz kanał, treść, termin i cykl. Nie dają prawa do przeglądania cudzych prywatnych przypomnień.

Konkursy: /konkursy, ustaw kanał i filtr powiadomień. Bot informuje o nowych otwartych naborach, nie odtwarza całej listy. Zawsze odsyłaj do regulaminu organizatora.

## Dla administratora

Zobacz [scenariusze konfiguracji](/docs/recipes). Ustaw tylko kanały, które mają być obsługiwane.

## Najczęstsze problemy

Brak wątku: sprawdź konfigurację, Create Public Threads i rodzaj wiadomości.

Zobacz [pierwsze kroki](/docs/start), [komendy](/docs/commands), [ustawienia](/docs/settings) i [FAQ](/docs/faq).
