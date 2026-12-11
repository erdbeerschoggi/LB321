# 03 Architektur

![Architektur](architektur.png)

Die Architektur zeigt API-Gateway, vier fachliche Services mit je eigener Datenbank, den EventLogService und RabbitMQ als gemeinsame Message Queue (LZ 1.9).

## Komponenten und Begründung (LZ 2.1, 2.2, 2.5)
Kategorien von Systemkomponenten in unserem System: API-Gateway, Message Queue, Anwendungsservices, Datenhaltung, Authentisierung, Containerplattform sowie Monitoring und Logging.

| Komponente | Kategorie | Warum diese und keine andere? |
| --- | --- | --- |
| nginx | API-Gateway | Einziger Eingang von aussen: Routing auf die Services, Correlation-ID und später zentrale Zugriffskontrolle. nginx ist leichtgewichtig, in Docker als Image verfügbar und für reines Routing genügend. Kong oder Traefik könnten mehr (Rate Limiting, Plugins), wären aber für diesen Umfang überdimensioniert. |
| RabbitMQ | Message Queue | Entkoppelt die Services: Sie publizieren Events, der EventLogService abonniert sie. Der Exchange erlaubt Pub-Sub. RabbitMQ hat eine Management-Oberfläche und ist einfach aufzusetzen. Kafka wäre für riesige Datenmengen gedacht und für unseren Fall zu aufwendig. |
| SQLite je Service | Datenhaltung | Jeder Service besitzt seine Daten (Database per Service), das hält die Kopplung tief. SQLite braucht keinen zusätzlichen Container und genügt für die Projektgrösse. Nachteil: nur ein Schreiber gleichzeitig, kaum horizontale Skalierung. In Produktion wären MariaDB oder PostgreSQL besser. |
| ASP.NET Core Minimal API (Article-, Auth-, Client-, Order-, EventLogService) | Anwendungsservices | C# und .NET sind aus dem Unterricht bekannt. Minimal APIs sind schlank und liefern OpenAPI/Swagger direkt mit. Jeder Service läuft in einem eigenen Container. |
| Benutzerdatei (users.json) | Externe Benutzerverwaltung | Die Aufgabenstellung verlangt eine externe Benutzerverwaltung. Eine Datei genügt, ein LDAP-Server wäre die produktive Variante. |
| Docker und Docker Compose | Containerplattform | Reproduzierbare Umgebung, ein Befehl startet alles (siehe unten). |

## Schnittstellen (LZ 3.3)
| Von | Nach | Art | Herausforderung |
| --- | --- | --- | --- |
| Client | Gateway | HTTP/REST | Nur das Gateway ist von aussen erreichbar. Die Entwicklungsports 8011–8015 dürfen in Produktion nicht offen sein. |
| Gateway | Services | HTTP/REST | Routen und Namen müssen exakt stimmen (Compose-Servicename klein geschrieben). Das Gateway startet nicht, wenn ein Zielhost nicht auflösbar ist. Das Authorization-Header muss durchgereicht werden. |
| Services | RabbitMQ | Publish | Der Broker muss bereit sein, bevor ein Service startet (`service_healthy`). Bei Ausfall gehen Events verloren, wenn es keine Wiederholung gibt. Die Nachrichtenformate müssen versioniert und kompatibel bleiben. |
| RabbitMQ | EventLogService | Subscribe | Der Subscriber läuft dauerhaft im Hintergrund (Hosted Service), nicht pro HTTP-Request. Verbindungsabbrüche und doppelte Zustellung müssen behandelt werden. |
| Client | AuthService (via Gateway) | HTTP/REST | Das JWT muss bei allen weiteren Aufrufen mitgesendet werden. Das gemeinsame Secret muss in allen Services identisch sein. |

## Pub-Sub und CQRS (LZ 3.1, 1.5)
**Pub-Sub:** Ein Publisher sendet ein Ereignis an einen Exchange von RabbitMQ, ohne zu wissen, wer es empfängt. Subscriber binden sich mit einer Queue an den Exchange und erhalten die Nachrichten. Vorteile: lose Kopplung, neue Abonnenten (z. B. ein Statistik-Service) lassen sich ohne Änderung der Publisher ergänzen, und der Sender wartet nicht auf den Empfänger. Bei uns publizieren alle Services ihre Commands (z. B. `ArticleService.Command.NewArticle`) auf den Exchange `ZuckererEventSource`, und der EventLogService speichert sie. Ein zweites Beispiel: Der OrderService publiziert beim Kommissionieren `OrderService.Command.PickOrder`, und der ArticleService hat diesen Routing-Key abonniert und bucht daraufhin den Bestand ab. Die beiden Services kennen sich nicht, sie sind nur über die Queue verbunden.

**CQRS (Command Query Responsibility Segregation):** Lesen (Query, HTTP GET) und Ändern (Command, HTTP POST/PUT/DELETE) werden getrennt modelliert. Commands verändern den Zustand und erzeugen ein Event, Queries liefern nur Daten und ändern nichts. Das macht die API klar und erlaubt, Lese- und Schreibseite unterschiedlich zu skalieren.

**Transaktion in verteilten Systemen:** Innerhalb eines Services ist eine klassische ACID-Transaktion möglich (z. B. Bestellung und Positionen in der eigenen SQLite-Datenbank). Über Service-Grenzen hinweg gibt es keine einfache Transaktion. Man arbeitet mit Events und Eventual Consistency, bei Fehlern mit ausgleichenden Aktionen (Saga-Idee). Beispiel: Wird eine Bestellung kommissioniert, wird ein Event gesendet, und der Bestand im ArticleService wird danach angepasst.

## Authentisierung und Autorisierung (LZ 3.2)
**Warum nötig:** Ohne Authentisierung (Wer bist du?) kann jeder Artikel ändern oder Bestellungen einsehen. Autorisierung (Was darfst du?) trennt Rollen: Mitarbeiter (Gruppe `staff`) pflegen Artikel und kommissionieren Bestellungen, Kunden (Gruppe `customer`) sehen und ändern nur ihre eigenen Daten. Der Datenschutz verlangt dies ausserdem für Kundendaten.

**Umsetzung:** Der AuthService prüft Benutzername und Passwort gegen die Benutzerdatei und stellt ein signiertes JWT (HS256) mit den Gruppen als Claims aus. Das Token ist begrenzt gültig und kann über `/refresh` verlängert werden, solange es nicht abgelaufen ist. Die anderen Services prüfen die Signatur lokal mit dem gemeinsamen Secret (`JwtSettings__Secret` aus `.env`) und lesen die Gruppen aus dem Token. Es ist kein Aufruf des AuthService pro Request nötig, das ist skalierbar. Risiko: Wer das Secret kennt, kann Tokens fälschen. Es darf deshalb nicht im Git stehen.

## Ereignisverwaltung / Event-Sourcing (LZ 2.6)
**Begründung:** In einem verteilten System ändern mehrere Services Daten. Ohne zentrale Ereignisverwaltung weiss niemand, was wann und durch wen geschah. Beim Event-Sourcing wird jede Änderung als unveränderliches Ereignis gespeichert, und der Zustand lässt sich daraus wiederherstellen (ab dem gesicherten Bezugspunkt nach dem ETL). Das bringt Nachvollziehbarkeit (Audit), Fehleranalyse und Wiederherstellung.

**Warum steht der EventLogService nicht im Gateway?** Er ist reiner Konsument der Message Queue und wird von keinem Client gebraucht. Er enthält sämtliche Änderungen und damit auch sensible Daten, und der Log darf nicht von aussen manipuliert oder ausgelesen werden. Ohne Gateway-Route verkleinert sich die Angriffsfläche. Nur intern, für Entwicklung und Wartung, ist er über Port 8015 erreichbar.

## Skalierung und Container (LZ 4.1, 4.2)
**Vertikal (Scale Up):** Ein einzelner Server erhält mehr CPU, RAM oder Speicher. Das ist einfach, hat aber eine physische Grenze, bleibt ein Single Point of Failure und wurde von Zuckerer geprüft und abgelehnt. **Horizontal (Scale Out):** Es kommen weitere Instanzen dazu, und eine Lastverteilung (z. B. das Gateway) verteilt die Anfragen. Das skaliert besser und erhöht die Ausfallsicherheit, setzt aber zustandslose Services voraus. Unsere Services sind dank JWT zustandslos. Die SQLite-Datenbank wäre bei mehreren Instanzen die Grenze.

**Vorteile von Docker:** Eine Anwendung läuft mit allen Abhängigkeiten in einem isolierten, reproduzierbaren Container («läuft auf jedem Rechner gleich»). Container starten schneller und brauchen weniger Ressourcen als virtuelle Maschinen, Docker Compose beschreibt das Gesamtsystem als Code (`docker-compose.yml`), und einzelne Services lassen sich unabhängig bauen und ersetzen.
