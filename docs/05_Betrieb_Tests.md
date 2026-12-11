# 05 Betrieb und Tests

> Abschnitte mit **[EIGENE ERGEBNISSE]** musst du selbst durchführen und mit echten Ausgaben füllen. Erfundene Ergebnisse zählen nicht und fallen bei Rückfragen auf. Die vorbereiteten Szenarien sind Vorschläge, die du ausprobierst.

## Monitoring-Plan (LZ 2.3, 4.5)
| Komponente | Wie prüfen? | Folge bei Ausfall |
| --- | --- | --- |
| ApiGateway | `curl http://localhost:8000/` (HTTP 200), `docker compose ps` | Kein Client kommt mehr ans System. Totalausfall von aussen. |
| MessageQueue | RabbitMQ-Oberfläche (:8001), `rabbitmq-diagnostics -q ping`, Healthcheck im Compose | Services können keine Events publizieren, der EventLog bleibt leer. Die Funktionen laufen teilweise weiter, aber die Nachvollziehbarkeit geht verloren. |
| ArticleService | GET /health | Keine Artikelansicht, kein Wareneingang, Bestellungen können nicht gegen den Bestand geprüft werden. |
| AuthService | GET /health, Test-Login | Kein Login, keine neuen Tokens. Bereits ausgestellte Tokens bleiben bis zum Ablauf gültig. |
| ClientService | GET /health | Keine Registrierung, keine Kundendaten. |
| OrderService | GET /health | Keine neuen Bestellungen, kein Kommissionieren. |
| EventLogService | GET /health, `GET /events/count` steigt bei Aktivität | Events werden nicht protokolliert (Queue puffert zunächst), Nachvollziehbarkeit lückenhaft. |
| SQLite-Dateien (Volumes) | Datei vorhanden und beschreibbar, Datenbank-Zugriff im Health-Check | Service kann nicht lesen oder schreiben, Datenverlust bei fehlendem Volume. |

**Prometheus (5 Sätze):** Prometheus sammelt Metriken (z. B. Anfragen pro Sekunde, Antwortzeiten, Speicher, Fehlerraten) aktiv bei den Services ab und speichert sie als Zeitreihen. So erkennt man Trends und Engpässe, bevor ein Ausfall eintritt. Mit Alertmanager lassen sich Alarme bei Schwellwerten auslösen, und Grafana visualisiert die Daten in Dashboards. Ein Health-Check sagt nur «läuft oder läuft nicht», Prometheus zeigt dagegen den Verlauf und die Ursache (z. B. steigende Latenz). In einem System mit vielen Containern ist diese zentrale Sicht unverzichtbar, weil man nicht jeden Container von Hand prüfen kann.

## Logging und Correlation-ID
Das Gateway erzeugt pro Anfrage eine `$request_id` und reicht sie als Header `X-Correlation-ID` weiter. Jeder Service liest den Header in einer Middleware und schreibt die ID in jede Logzeile. So lässt sich eine Anfrage über Gateway und Services hinweg verfolgen.

**[EIGENE ERGEBNISSE]** Führe eine Anfrage über das Gateway aus und füge den Logauszug mit der gleichen ID aus Gateway und Service ein:
```
docker compose logs ApiGateway articleservice | findstr <ID>      (Windows)
docker compose logs ApiGateway articleservice | grep <ID>         (Linux/Mac)
```
Gateway-Zeile: `...`
Service-Zeile: `...`

**Elastic-Stack (LA 0121):**
| | Komponente | Zweck |
| --- | --- | --- |
| E | Elasticsearch | Speichert und durchsucht die Logdaten (Suchmaschine/Datenbank) |
| L | Logstash | Sammelt Logs aus verschiedenen Quellen, wandelt sie um und leitet sie weiter |
| K | Kibana | Weboberfläche zum Suchen und Visualisieren der Logs |

## Tests (LZ 4.6)
Automatisierte Tests im Projekt `src/Warehouse/ServiceTests` (xUnit, ausführen mit `dotnet test`). Sie starten die Services im Speicher, mit eigener SQLite-Datei und ohne RabbitMQ (ein Fake-Publisher merkt sich die Events). Dazu kommen manuelle Aufrufe mit der Datei `ArticleService.http` und Swagger.

| Service | Test (Methode) | Erwartung | Ergebnis |
| --- | --- | --- | --- |
| ArticleService | `GetArticles_WithoutToken_Returns401` | 401 | **[EIGEN: bestanden / fehlgeschlagen + Datum]** |
| ArticleService | `PostArticle_AsCustomer_Returns403` | 403 | |
| ArticleService | `PostArticle_AsStaff_Returns201_AndPublishesEvent` | 201 und Event `NewArticle` | |
| ArticleService | `PostArticle_EmptyName_Returns400` | 400 | |
| ArticleService | `GoodsReceipt_IncreasesStock` | 200, Bestand 5 | |
| ArticleService | `GoodsReceipt_NegativeQuantity_Returns400` | 400 | |
| ArticleService | `Health_WithoutToken_Returns200` | 200 | |
| AuthService | `Login_WithValidCredentials_ReturnsToken` | 200 mit Token | |
| AuthService | `Login_WithWrongPassword_Returns401` | 401 | |
| AuthService | `Refresh_WithoutToken_Returns401` | 401 | |
| OrderService | `CreateOrder_WithoutItems_Returns400` | 400 | |
| OrderService | `Ship_DirectlyFromOpen_Returns409` | 409 | |
| OrderService | `FullFlow_Open_Picked_ReadyToShip_Shipped` | 200 je Schritt, Event `PickOrder` | |
| OrderService | `Customer_CannotPickOrder_Returns403` | 403 | |
| Gesamtsystem (manuell) | Bestellung kommissionieren, danach `GET /articles` | Bestand ist um die Bestellmenge gesunken | |
| Gesamtsystem (manuell) | Nach einer Aktion `GET /events/count` (EventLog, Port 8015) | Zähler steigt | |

**Automatisiert gegen manuell (4 Sätze):** Automatisierte Tests laufen schnell und beliebig oft mit gleichem Ergebnis, sie decken Regressionen nach jeder Änderung auf und passen gut in eine Build-Pipeline. Bei vielen Services ist das entscheidend, weil niemand alle Aufrufe von Hand wiederholen will. Manuelle Tests (Swagger, `.http`) sind für die erste Exploration und für neue Szenarien flexibler und brauchen keinen Testcode, sie sind aber langsam, fehleranfällig und nicht reproduzierbar. Wir bewerten die Kombination als sinnvoll: manuell erkunden, dann die wichtigen Fälle automatisieren.

## Fehleranalysen (LZ 4.7), mindestens 4
> **[EIGENE ERGEBNISSE]** Provoziere jeden Fehler wirklich, notiere das echte Symptom (Fehlermeldung, Statuscode, Logzeile) und wie du die Ursache gefunden hast. Die Spalte «Symptom» ist eine Erwartung, die du an deinem System bestätigen oder korrigieren musst.

| Nr | Fehler provoziert | Symptom (erwartet, prüfen) | Ursache gefunden mit | Lösung |
| --- | --- | --- | --- | --- |
| 1 | Einen Service stoppen: `docker compose stop articleservice` | Gateway antwortet 502 Bad Gateway für /api/ArticleService, andere Routen gehen weiter | `docker compose ps`, Gateway-Log, GET /health | `docker compose start articleservice`, `restart: always` |
| 2 | Falsches `JWTSECRET` in einem Service (nur dort ändern) | Login klappt, aber Artikel-Aufrufe mit gültigem Token geben 401 | Service-Log (Signaturfehler), Vergleich der Secrets | Gleiches Secret in `.env` für alle Services, neu starten |
| 3 | Falsche RabbitMQ-URI (z. B. falscher Host) | Service startet nicht oder der Publish schlägt fehl, EventLog bekommt keine Events | `docker compose logs`, RabbitMQ-Oberfläche (keine Verbindung) | URI in `.env` korrigieren |
| 4 | Servicename im Gateway falsch geschrieben (z. B. `ArticleService` statt `articleservice`) | nginx startet nicht oder antwortet 502, Meldung «host not found in upstream» | `docker compose logs ApiGateway` | Compose-Servicename klein schreiben, Gateway neu starten |
| 5 | Falscher Datenpfad: in `docker-compose.yml` bei einem Service `ConnectionStrings__Db=Data Source=/daten/Articles.sqlite` (Ordner existiert im Container nicht) | Service startet nicht oder antwortet mit 500, Meldung «SQLite Error 14: unable to open database file» | `docker compose logs articleservice` | Pfad auf `/data/...` zurücksetzen (dort liegt das gemountete Volume) |
| 6 | Healthcheck mit `curl`, das im Image fehlt (im `Dockerfile` die Zeile `apt-get install ... curl` auskommentieren und neu bauen) | Container wird `unhealthy`, obwohl der Service läuft (`docker compose ps`) | `docker inspect --format "{{json .State.Health}}" <container>` | `curl` im Dockerfile installieren |

## Herausforderungen bei der Fehlersuche in verteilten Systemen
Eine einzelne Anfrage läuft durch Gateway, Service und Message Queue, der Fehler kann in jedem Glied liegen. Logs sind auf mehrere Container verteilt, und ohne Correlation-ID lassen sich Einträge verschiedener Services nicht einer Anfrage zuordnen. Fehler sind oft nur zeitweise sichtbar, etwa bei Race Conditions in der Startreihenfolge (Service startet vor RabbitMQ). Asynchrone Events erschweren die Analyse, weil Ursache und Wirkung zeitlich auseinanderliegen und ein verlorenes Event keine Fehlermeldung beim Sender erzeugt. Die Symptome täuschen häufig: Ein 502 am Gateway sagt nicht, ob der Service abgestürzt ist, nicht erreichbar ist oder nur langsam antwortet. Konfigurationsfehler (Secret, Port, Name) sind in mehreren Containern zu finden und nicht nur an einem Ort. Gegenmassnahmen sind Health-Checks, zentrale Logs mit Correlation-ID, Monitoring-Metriken und das EventLog zur Nachvollziehbarkeit. Wichtig ist ein systematisches Vorgehen von aussen nach innen: Gateway, Service, Queue, Datenbank.
