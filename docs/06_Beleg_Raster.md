# 06 Beleg zum Bewertungsraster

Legende: **Text ✔** = Text vorhanden (vor Abgabe nochmals lesen und mit eigenen Worten prüfen). **Praxis ☐** = erst abhaken, wenn Code, Test oder Screenshot wirklich vorhanden ist.

| LZ | Ich kann ... | Beleg | Erledigt |
| --- | --- | --- | --- |
| 1.1 | Softwaresystemstrukturen beschreiben | docs/01_Analyse.md, Abschnitt 2 | Text ✔ |
| 1.2 | Vor- und Nachteile verteilter Systeme analysieren | docs/01_Analyse.md, Abschnitt 3 | Text ✔ |
| 1.3 | Monolith, Microservices, Client-Server unterscheiden | docs/01_Analyse.md, Abschnitt 2 | Text ✔ |
| 1.4 | Strangler-Pattern erläutern und begründen | docs/02_Migration.md, Abschnitte 1 und 2 | Text ✔ |
| 1.5 | Transaktion, CQRS, Event-Sourcing erklären | docs/03_Architektur.md, «Pub-Sub und CQRS» und «Ereignisverwaltung» | Text ✔ |
| 1.6 | Vorteile gegenüber zentralisierten Systemen bewerten | docs/01_Analyse.md, Abschnitt 4 | Text ✔ |
| 1.7 | Migrationsherausforderungen analysieren | docs/02_Migration.md, Abschnitte 3 und 4 | Text ✔ |
| 1.8 | Anwendungsfälle für Architekturen bestimmen | docs/01_Analyse.md, Abschnitt 2 («Anwendungsfälle») | Text ✔ |
| 1.9 | Modellarchitektur entwerfen | docs/architektur.png, eingebunden in docs/03_Architektur.md | Text ✔ |
| 2.1 | Kategorien von Systemkomponenten aufzählen | docs/03_Architektur.md, «Komponenten und Begründung» | Text ✔ |
| 2.2 | Message-Queues wie RabbitMQ erklären | docs/03_Architektur.md (Komponentenzeile RabbitMQ) und «Pub-Sub» | Text ✔ |
| 2.3 | Vorteile von Monitoring-Tools wie Prometheus begründen | docs/05_Betrieb_Tests.md, «Prometheus» | Text ✔ |
| 2.4 | Herausforderungen lokaler Entwicklung beschreiben | docs/01_Analyse.md, Abschnitt 3 (Zeile «Entwicklung») | Text ✔ |
| 2.5 | Anwendungsfälle für Komponentenkategorien bestimmen | docs/03_Architektur.md, Spalte «Warum diese und keine andere?» | Text ✔ |
| 2.6 | Notwendigkeit von Ereignisverwaltung begründen | docs/03_Architektur.md, «Ereignisverwaltung / Event-Sourcing» | Text ✔ |
| B1 | Systemkomponenten gezielt anwenden (Advanced) | docker/docker-compose.yml, docker/ApiGateway/conf, laufendes Compose (Screenshot `docker compose ps`) | Praxis ☐ |
| 3.1 | Pub-Sub erklären | docs/03_Architektur.md, «Pub-Sub und CQRS» | Text ✔ |
| 3.2 | Authentifizierung und Autorisierung begründen | docs/03_Architektur.md, «Authentisierung und Autorisierung» | Text ✔ |
| 3.3 | Herausforderungen bei Schnittstellen beschreiben | docs/03_Architektur.md, Tabelle «Schnittstellen» | Text ✔ |
| C1 | Systemteile über Schnittstellen verbinden (Advanced) | Gateway-Routen, laufendes Compose, Login-zu-Artikel-Aufruf mit JWT, Event im EventLog | Praxis ☐ |
| 4.1 | Vorteile von Containern erklären | docs/03_Architektur.md, «Skalierung und Container» | Text ✔ |
| 4.2 | horizontale und vertikale Skalierung beschreiben | docs/03_Architektur.md, «Skalierung und Container» | Text ✔ |
| 4.3 | Notwendigkeit der Dokumentation begründen | docs/04_Services_API.md, «Warum OpenAPI/Swagger?» | Text ✔ |
| 4.4 | Vorteile von OpenAPI erläutern | docs/04_Services_API.md, «Warum OpenAPI/Swagger?» | Text ✔ |
| 4.5 | Methoden zur Funktionsprüfung beschreiben | docs/05_Betrieb_Tests.md, «Monitoring-Plan» | Text ✔ |
| 4.6 | Automatisierte gegen manuelle Tests bewerten | docs/05_Betrieb_Tests.md, «Tests» | Text ✔ (Testergebnisse: Praxis ☐) |
| 4.7 | Herausforderungen der Fehlerbehebung analysieren | docs/05_Betrieb_Tests.md, «Fehleranalysen» und «Herausforderungen» | Text ✔ (eigene Fehleranalysen: Praxis ☐) |
| 4.8 | Microservice für API-Spezifikation implementieren | src/Warehouse/* (alle Services), docs/04_Services_API.md als Spezifikation, `dotnet test` | Praxis ☐ |
