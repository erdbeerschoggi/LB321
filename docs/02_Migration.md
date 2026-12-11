# 02 Migration

## 1. Strangler-Pattern erklärt (LZ 1.4)
Beim Strangler-Pattern wird ein altes System nicht auf einen Schlag ersetzt, sondern Funktion für Funktion durch neue Services abgelöst. Vor das Altsystem wird eine Fassade gestellt (bei uns das API-Gateway nginx). Sie leitet jede Anfrage entweder ans alte System oder an einen neuen Service weiter. Sobald ein neuer Service eine Funktion übernommen hat, wird die Route umgeleitet, und das Altsystem «verdorrt» schrittweise, bis es abgeschaltet werden kann. Für Zuckerer passt das gut: Die Lagerverwaltung läuft im Tagesgeschäft und darf nicht ausfallen. Wir können zuerst Artikel, dann Kunden und Bestellungen migrieren und bei Problemen die Route wieder aufs Altsystem zurückstellen.

## 2. Strategievergleich
| Kriterium | Big Bang | Strangler |
| --- | --- | --- |
| Verfügbarkeit während Migration | Beim Umschalten gibt es ein Zeitfenster ohne System oder mit unbekannter Stabilität. | Hoch: Das Altsystem läuft weiter, neue Services kommen einzeln dazu. |
| Risiko Totalausfall | Hoch: Alles wird gleichzeitig gewechselt, ein Fehler betrifft das ganze System. | Tief: Ein Fehler betrifft nur den gerade migrierten Teil. |
| Schrittweise Einführung | Nicht möglich, nur ganz oder gar nicht. | Kernidee: Funktion für Funktion, Service für Service. |
| Rückkehr bei Problemen | Schwierig und teuer (Rollback des ganzen Systems, Datenrückführung). | Einfach: Route im Gateway zurück aufs Altsystem. |
| Daten und Abhängigkeiten | Daten werden einmal komplett übernommen, was einfach ist. Abhängigkeiten müssen alle gleichzeitig stimmen. | Daten und Abhängigkeiten müssen zeitweise in beiden Systemen konsistent bleiben (Synchronisation). Das ist anspruchsvoll. |
| Aufwand | Kürzere Gesamtdauer, aber hoher Testaufwand vor der Umschaltung. | Mehr Gesamtaufwand (Fassade, Parallelbetrieb, Synchronisation), dafür verteilt und besser planbar. |

**Entscheid für Zuckerer:** Wir empfehlen das Strangler-Pattern, weil (1) das Lager im Tagesgeschäft laufend verfügbar sein muss, (2) das Risiko eines Totalausfalls bei einem Familienunternehmen ohne grosse IT-Abteilung klein bleiben soll, (3) wir bei Problemen einzelne Routen einfach zurückstellen können und (4) die fachliche Trennung in Artikel, Kunden und Bestellungen eine schrittweise Ablösung ermöglicht.

**Was wir im Projekt tatsächlich tun und warum:** Wir bauen die Services in einer festen Reihenfolge (Gateway und Message Queue, dann ArticleService, AuthService, ClientService, OrderService, EventLogService) und schalten sie über das Gateway frei. Das entspricht dem Strangler-Gedanken. Die Daten übernehmen wir aber nicht laufend, sondern einmalig per ETL-Programm (siehe Abschnitt 6). Es gibt im Schulprojekt keinen echten Parallelbetrieb mit Tagesgeschäft, deshalb ist unsere Datenübernahme näher am Big Bang. In einem echten Projekt würden wir pro Service migrieren und dazwischen synchronisieren.

## 3. Herausforderungen der Migration (LZ 1.7)
- **Datenübernahme und Datenqualität:** Das Altsystem liegt in MariaDB, die neuen Services nutzen je eine eigene SQLite-Datenbank. Das Schema muss auf mehrere Datenbanken aufgeteilt werden (z. B. Artikel und Bestellungen). Die Beziehungen, die im Altsystem über die Tabelle `OrderDetails` und Fremdschlüssel liefen, werden zu Verweisen zwischen Services. Doppelte oder fehlerhafte Altdaten fallen erst beim Import auf.
- **Verteilte Konsistenz statt einer Transaktion:** Im Monolithen liessen sich Bestellung und Lagerbestand in einer Datenbanktransaktion ändern. Verteilt geht das nicht mehr einfach. Der Mangel des Altsystems, dass der Lagerbestand bei Open → Processed nicht abgebucht wird, muss im neuen System bewusst gelöst werden (Event vom OrderService, Verbuchung im ArticleService).
- **Bezugspunkt für Event-Sourcing:** Der EventLog kann den Zustand nur wiederherstellen, wenn der Datenstand nach dem Import als Ausgangspunkt gesichert wird (Backup der SQLite-Dateien nach dem ETL).
- **Parallelbetrieb und Rückfallplan:** Bei Strangler laufen beide Systeme parallel. Daten müssen synchron bleiben, und ein Rollback muss geplant sein.
- **Neue Betriebsanforderungen:** Mehr Container brauchen Monitoring, zentrale Logs, Secrets-Verwaltung und Know-how im Team, das beim Altsystem nicht nötig war.
- **Sicherheit:** Im Altsystem standen DB-Zugangsdaten im Quellcode. Neu laufen Authentisierung und Autorisierung über JWT, und Secrets liegen in `.env` (nicht im Git).

## 4. Risiken und Gegenmassnahmen
| Risiko | Gegenmassnahme |
| --- | --- |
| Datenverlust oder -fehler beim ETL | Zählkontrolle (Anzahl Datensätze alt gegen neu), Backup des Altsystems vor dem Import, Import wiederholbar gestalten (Daten vor dem Import leeren). |
| Ausfall von RabbitMQ oder Gateway als zentrale Komponenten | Healthchecks und `restart: always`, Monitoring-Plan (siehe 05_Betrieb_Tests.md), `depends_on` mit `service_healthy`. |
| Inkonsistente Daten zwischen Services | Events über die Message Queue, EventLog als Nachvollziehbarkeit, fachliche Zuständigkeit klar pro Service. |
| Secrets im Git (z. B. JWT-Secret) | `.env` steht in `.gitignore`, im Repository nur `.env.example`. |
| Unterschätzter Betriebsaufwand | Logging mit Correlation-ID, Health-Checks, Doku (README, OpenAPI). |

## 5. Migrationsablauf (4 bis 6 Schritte)
| Schritt | Abgelöster Teil | Abhängigkeiten | Daten | Prüfung |
| --- | --- | --- | --- | --- |
| 1 | Infrastruktur: Gateway und Message Queue | keine | keine | `docker compose up`, http://localhost:8000 und RabbitMQ-Oberfläche (:8001) erreichbar |
| 2 | Artikelverwaltung (Artikel, Kategorien, Wareneingang) | Gateway, RabbitMQ | Artikel und Kategorien aus dem Altsystem | GET über das Gateway liefert die Artikel, Wareneingang erhöht den Bestand |
| 3 | Authentisierung | Benutzerdatei | Benutzer und Gruppen (aus Datei) | Login liefert JWT mit Gruppen, Artikel-POST ohne Token gibt 401 |
| 4 | Kundenverwaltung | AuthService (JWT) | Kunden aus dem Altsystem | Registrieren, ändern, löschen funktionieren |
| 5 | Bestellungen (Open → Picked → ReadyToShip → Shipped) | ClientService, ArticleService (Bestand) | Bestellungen mit Positionen | Statuswechsel nur in erlaubter Reihenfolge, Bestand wird abgebucht |
| 6 | Ereignisprotokoll und Altsystem abschalten | alle Services publizieren Events | Backup als Bezugspunkt | EventLog zählt Events, Zählkontrolle bestanden, Altsystem kann abgeschaltet werden |

## 6. ETL
**Variante und Begründung:** Wir wählen **Variante 1: ein vollständiger Export** aus der MariaDB des Altsystems. Gründe: Die Datenmenge und das Schema sind klein, die Beziehungen zwischen Artikeln, Kunden und Bestellungen bleiben bei einem gemeinsamen Export konsistent, und der Ablauf ist wiederholbar und prüfbar.

**Ablauf (Projekt `src/Warehouse/ETL`):**
1. **Extract:** Das Programm liest Kategorien, Artikel, Lagerbestand, Kunden, Bestellungen und Bestellpositionen per SQL aus der MariaDB und schreibt alles in `docker/ETL-data/export.json`.
2. **Transform:** Der Lagerbestand pro Warenhaus wird zu einer Summe pro Artikel zusammengefasst (Vereinfachung: Das neue System führt keine einzelnen Warenhäuser mehr). Die Altstatus werden auf die neuen Status abgebildet: `open` und `paid` → `Open`, `prepared` → `ReadyToShip`, `processed` → `Shipped`. Preise werden als `decimal` übernommen.
3. **Load:** Das ETL meldet sich als Mitarbeiter beim AuthService an und ruft über das Gateway die Import-Endpunkte (`POST /import?replace=true`) von ArticleService, ClientService und OrderService auf. Die IDs aus dem Altsystem bleiben erhalten, damit Bestellungen weiterhin auf die richtigen Kunden und Artikel zeigen. Jeder Import publiziert ein Event (`...Command.Import`). Damit steht im EventLog ein Bezugspunkt für den Datenstand nach der Migration.

**Bekannte Einschränkungen:** Passwörter und Benutzer des Altsystems werden nicht übernommen (die Benutzerverwaltung ist extern, siehe `users.json`). Importierte Kunden haben keinen Login-Namen und können sich deshalb nicht über `/clients/me` anmelden, importierte Bestellungen sind nur für Mitarbeiter sichtbar. Der Wiederholungslauf ersetzt die Daten (`replace=true`).

**Zählkontrolle (Screenshot):** **[EIGENE ERGEBNISSE]** Das ETL gibt die Anzahl der gelesenen Datensätze aus. Prüfe die neue Seite über das Gateway (z. B. Swagger oder `.http`: `GET /articles`, `GET /clients`, `GET /orders` mit Mitarbeiter-Token) und vergleiche. Zusätzlich: Im Altsystem (phpMyAdmin) `SELECT COUNT(*)` je Tabelle. Füge Screenshots ein und fülle die Tabelle:

| Objekt | Anzahl Altsystem | Anzahl neu | Gleich? |
| --- | --- | --- | --- |
| Kategorien | | | |
| Artikel | | | |
| Kunden | | | |
| Bestellungen | | | |
| Bestellpositionen | | | |

(Der Bestand eines Artikels im neuen System muss der Summe über alle Warenhäuser im Altsystem entsprechen: Stichprobe mit mindestens 3 Artikeln.)
