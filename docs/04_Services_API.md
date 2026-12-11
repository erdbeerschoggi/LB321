# 04 Services und API

Alle Services erwarten (ausser Login und Kunden-Registrierung) ein JWT im Header `Authorization: Bearer <token>`. Gruppen: `staff` (Mitarbeiter) und `customer` (Kunden). **Art** = Query (liest nur) oder Command (ändert und publiziert ein Event). Diese Tabellen sind die Spezifikation, nach der implementiert wird. **Passe sie an, falls dein Code abweicht**, damit Doku und Code übereinstimmen.

## ArticleService (Port 8011, Gateway /api/ArticleService)
| Methode | Pfad | Art | Beschreibung | Antworten |
| --- | --- | --- | --- | --- |
| GET | /articles | Query | Liste aller Artikel (inkl. Kategorie und Bestand) | 200, 401 |
| GET | /articles/{id} | Query | Ein Artikel | 200, 401, 404 |
| POST | /articles | Command | Neuen Artikel anlegen (Gruppe staff) | 201, 400, 401, 403 |
| PUT | /articles/{id} | Command | Artikel ändern (staff) | 200, 400, 401, 403, 404 |
| POST | /articles/{id}/goods-receipt | Command | Wareneingang verbuchen, erhöht den Bestand um `quantity` (staff) | 200, 400 (Menge ≤ 0), 401, 403, 404 |
| GET | /categories | Query | Alle Kategorien | 200, 401 |
| POST | /categories | Command | Kategorie anlegen (staff) | 201, 400, 401, 403 |
| GET | /health | Query | Health-Check, ohne Token | 200 |

## AuthService (Port 8012, Gateway /api/AuthService)
| Methode | Pfad | Art | Beschreibung | Antworten |
| --- | --- | --- | --- | --- |
| POST | /login | Command | Body `{username, password}`. Prüft gegen die Benutzerdatei und liefert ein JWT mit Gruppen. Fehlermeldung verrät nicht, ob Benutzer oder Passwort falsch ist. | 200, 400, 401 |
| POST | /refresh | Command | Verlängert ein noch gültiges JWT (Bearer) | 200, 401 (abgelaufen oder ungültig) |
| GET | /health | Query | Health-Check | 200 |

## ClientService (Port 8013, Gateway /api/ClientService)
| Methode | Pfad | Art | Beschreibung | Antworten |
| --- | --- | --- | --- | --- |
| POST | /clients | Command | Kunde legt sein Profil an (mit Token, das Profil wird dem angemeldeten Benutzer zugeordnet) | 201, 400, 401, 409 (Profil existiert) |
| GET | /clients/me | Query | Eigene Daten des angemeldeten Kunden | 200, 401, 404 |
| PUT | /clients/me | Command | Eigene Daten ändern | 200, 400, 401 |
| DELETE | /clients/me | Command | Eigenen Eintrag löschen | 204, 401 |
| GET | /clients | Query | Alle Kunden (staff) | 200, 401, 403 |
| GET | /health | Query | Health-Check | 200 |

## OrderService (Port 8014, Gateway /api/OrderService)
Erlaubte Statuswechsel: `Open → Picked → ReadyToShip → Shipped`. Jeder andere Wechsel wird mit 409 abgelehnt.

| Methode | Pfad | Art | Beschreibung | Antworten |
| --- | --- | --- | --- | --- |
| POST | /orders | Command | Kunde gibt eine Bestellung auf (Positionen mit articleId und quantity), Status `Open` | 201, 400, 401 |
| GET | /orders | Query | Bestellungen (staff: alle, customer: nur eigene) | 200, 401 |
| GET | /orders/{id} | Query | Eine Bestellung | 200, 401, 403, 404 |
| POST | /orders/{id}/pick | Command | Mitarbeiter kommissioniert: `Open → Picked` (staff). Publiziert `OrderService.Command.PickOrder`, der ArticleService bucht daraufhin den Bestand ab. | 200, 401, 403, 404, 409 |
| POST | /orders/{id}/ready | Command | Als versandbereit markieren: `Picked → ReadyToShip` (staff) | 200, 401, 403, 404, 409 |
| POST | /orders/{id}/ship | Command | Als versendet markieren: `ReadyToShip → Shipped` (staff) | 200, 401, 403, 404, 409 |
| GET | /health | Query | Health-Check | 200 |

## EventLogService (Port 8015, nicht im Gateway)
Subscribed auf den Exchange `ZuckererEventSource` (Hintergrund-Dienst) und speichert jedes Event unverändert (append-only).

| Methode | Pfad | Art | Beschreibung | Antworten |
| --- | --- | --- | --- | --- |
| GET | /events | Query | Events, filterbar nach `type` (Routing-Key-Anfang), `since`, `until`, `limit` (staff) | 200, 401, 403 |
| GET | /events/count | Query | Anzahl gespeicherter Events, optional nach `type` (staff) | 200, 401, 403 |
| GET | /health | Query | Health-Check | 200 |

Port 8015 ist nur für die Entwicklung offen, im Gateway gibt es keine Route.

## Import-Endpunkte (nur für das ETL, Gruppe staff)
| Service | Pfad | Beschreibung | Antworten |
| --- | --- | --- | --- |
| ArticleService | POST /import?replace=true | Kategorien und Artikel mit den IDs des Altsystems importieren | 200, 400, 401, 403, 409 (Daten vorhanden, ohne `replace=true`) |
| ClientService | POST /import?replace=true | Kunden importieren | 200, 401, 403, 409 |
| OrderService | POST /import?replace=true | Bestellungen mit Positionen importieren | 200, 400 (unbekannter Status), 401, 403, 409 |

## Swagger / OpenAPI-Dokumentation
Jeder Service stellt Swagger bereit. Über das Gateway: `http://localhost:8000/api/ArticleService/swagger/index.html` (analog für Auth-, Client- und OrderService). Mit dem Knopf «Authorize» trägt man das JWT ein und kann die Endpunkte direkt ausprobieren.

## Warum OpenAPI/Swagger? (LZ 4.3, 4.4)
**Notwendigkeit der Dokumentation (LZ 4.3):** In einem verteilten System entwickeln und nutzen verschiedene Personen und Services die Schnittstellen. Ohne Dokumentation müssten sie den Code lesen oder raten, wie ein Service aufzurufen ist. Das führt zu Integrationsfehlern. Gute Dokumentation (README, Architektur, API-Beschreibung) macht den Betrieb, die Fehlersuche und die Einarbeitung neuer Teammitglieder möglich.

**Vorteile von OpenAPI (LZ 4.4):** OpenAPI beschreibt eine REST-API maschinenlesbar (Pfade, Parameter, Statuscodes, Datenformate). Die Spezifikation ist der Vertrag zwischen Anbieter und Nutzer. Swagger UI macht daraus eine interaktive Seite, auf der man Endpunkte direkt testen kann. Aus der Spezifikation lassen sich Client-Code und Tests generieren, und weil die Doku aus dem Code erzeugt wird (`.WithOpenApi()`), bleibt sie aktuell. Das spart Aufwand und senkt Fehler gegenüber handgeschriebenen Dokumenten.
