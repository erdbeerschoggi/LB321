# 01 Analyse

## 1. Antworten zur alten App (LA 4204)
> Diese Antworten stammen aus der Auswertung der Lehrunterlagen. **Prüfe sie an deiner eigenen Installation des Altsystems** (docker-compose up, http://localhost:41062/www/login.php, Login Test/test) und füge je einen Screenshot ein.

- **Datenobjekte:** Artikel, Artikelkategorien, Bestellungen mit Bestellpositionen, Lagerbestand und Warenhäuser. *(Prüfen: weitere Objekte wie Kunden in der GUI?)*
- **Kategorien:** Clothing, Chocolates, Cookies, Pastries.
- **Was passiert mit dem Lagerbestand bei Open → Processed?** Nichts. Beim Statuswechsel wird nur der Status der Bestellung gespeichert, der Lagerbestand wird nicht abgebucht. Das ist ein Fehler der Altapplikation. Codestelle: `orders_master_detail.php`, Zeilen 17–27 (Status-UPDATE ohne UPDATE auf die Tabelle Stock) und Zeilen 53–64 (Formular, das den Wechsel auslöst). Das neue System muss diesen Mangel beheben (siehe 02_Migration.md, Abschnitt 3).
- **Warenhäuser:** Zurich1, Zurich2, Hauptlager (Baden), Zentrallager Asien, Zentrallager Nordamerika.
- **Zuordnung Artikel zu Bestellung in der DB:** Über die Zwischentabelle `OrderDetails` (n:m-Beziehung zwischen Orders und Articles, inklusive Menge).
- **DB-Benutzer im PHP-Code:** `pw_checker` (nur Login) und `warehouse_admin` (alles andere). Die Zugangsdaten stehen im Klartext im Quellcode. Das ist ein Sicherheitsproblem, das wir im neuen System mit Umgebungsvariablen und JWT vermeiden.

## 2. Architekturen im Vergleich (LZ 1.1, 1.3, 1.8)
| Architektur | Aufbau | Passt zu Zuckerer, weil / weil nicht |
| --- | --- | --- |
| Monolith | Eine Codebasis, ein Deployment, eine gemeinsame Datenbank. Alle Funktionen (Artikel, Bestellungen, Login) laufen in einem Prozess. Das Altsystem ist so aufgebaut: PHP-Anwendung auf Apache mit einer MariaDB. | Passte, als die Firma klein war: einfach zu betreiben und zu verstehen. Passt heute nicht mehr: Die Firma ist gewachsen, mehrere Lagerstandorte brauchen Skalierung, und jede Änderung betrifft das ganze System. Vertikale Skalierung wurde geprüft und abgelehnt. |
| Client-Server | Clients (Browser, Apps) senden Anfragen an einen zentralen Server, der Logik und Daten hält. Das ist ein Kommunikationsmodell und kein Gegensatz zum Monolithen: Das Altsystem ist ein Monolith im Client-Server-Betrieb. | Gut für eine zentrale Lagerverwaltung mit Browser-Zugriff. Zu wenig, wenn der Server selbst zum Engpass wird und Partner-Systeme angebunden werden sollen. |
| Microservices | Mehrere kleine, unabhängig deploybare Services, je mit eigener Aufgabe und eigener Datenhaltung. Sie sprechen über REST und Events (Message Queue) miteinander. | Passt: Artikel, Kunden, Bestellungen und Login lassen sich fachlich trennen und einzeln skalieren (z. B. OrderService bei Spitzenlast). Der Kunde hat sich für diese Architektur entschieden. Preis: mehr Betriebsaufwand und verteilte Datenkonsistenz. |

**Anwendungsfälle (LZ 1.8):** Ein Monolith eignet sich für kleine Teams, klare Anforderungen und geringe Last (z. B. internes Tool einer kleinen Firma). Reines Client-Server passt für zentral betriebene Anwendungen mit überschaubarer Nutzerzahl. Microservices lohnen sich bei wachsender Last, mehreren Teams, unterschiedlichen Skalierungsbedürfnissen und der Anforderung, einzelne Teile unabhängig zu ändern. Genau diese Punkte treffen bei Zuckerer zu (Skalierbarkeit, Konnektivität und Erweiterbarkeit waren die Probleme der Altlast).

## 3. Vor- und Nachteile verteilter Systeme, analysiert (LZ 1.2)
| Aspekt | Vorteil | Nachteil | Bedeutung für Zuckerer |
| --- | --- | --- | --- |
| Skalierung | Einzelne Services lassen sich unabhängig und horizontal skalieren (mehr Container statt grösserer Server). | Zusätzliche Instanzen brauchen Lastverteilung. SQLite pro Service erlaubt kaum parallele Instanzen derselben Datenbank. | Spitzenlast bei Bestellungen kann gezielt abgefangen werden. Für echte Skalierung müsste man auf eine Server-DB wechseln. |
| Ausfallsicherheit | Fällt ein Service aus, laufen die anderen weiter (z. B. Artikelansicht trotz defektem OrderService). | Mehr Komponenten bedeuten mehr mögliche Fehlerstellen. Netzwerk und Message Queue werden selbst zu Single Points of Failure. | Das Lager kann weiterarbeiten, auch wenn einzelne Teile ausfallen. Gateway und RabbitMQ müssen besonders überwacht werden. |
| Datenkonsistenz | Jeder Service besitzt seine Daten, klare Verantwortung und lose Kopplung. | Keine einfache Transaktion über Services hinweg. Zustände sind nur eventuell konsistent (Eventual Consistency). | Eine Bestellung und die Lagerabbuchung geschehen in verschiedenen Services und brauchen Events. Das EventLog schafft Nachvollziehbarkeit. |
| Betrieb | Container machen Deployments reproduzierbar. Einzelne Services lassen sich einzeln aktualisieren. | Deutlich mehr Aufwand: Monitoring, Logging, Konfiguration, Secrets für sieben Container statt einer Anwendung. | Braucht Health-Checks, zentrale Logs und eine Correlation-ID, sonst ist die Fehlersuche kaum möglich. |
| Entwicklung (LZ 2.4) | Teams können Services getrennt entwickeln und testen. Technologien sind pro Service wählbar. | Lokale Entwicklung ist aufwendig: Docker, Ports, Startreihenfolge, mehrere Projekte, Abhängigkeit von RabbitMQ. Ein Fehler kann in jedem Glied der Kette liegen. | Mit `docker compose up` startet man alles gemeinsam. Man muss aber Abhängigkeiten (depends_on, Healthchecks) und gemeinsame Secrets sauber konfigurieren. |

## 4. Bewertung gegenüber zentralisiertem System (LZ 1.6)
Für Zuckerer ist das verteilte System dem zentralen Monolithen klar überlegen, weil die Altlast genau die Schwächen des Monolithen zeigt: fehlende Skalierbarkeit, keine Schnittstellen zu anderen Systemen und Änderungen mit hohem Risiko. Mit Microservices lassen sich Funktionen einzeln erweitern und über die API anbinden, und die Message Queue ermöglicht Echtzeit-Datenfluss und Automatisierung. Der Preis ist ein höherer Betriebs- und Entwicklungsaufwand sowie eventuelle Konsistenz statt einfacher Transaktionen. Bei einem kleinen Familienbetrieb ohne Wachstum würde ich den Monolithen vorziehen. Bei Zuckerer überwiegen wegen mehrerer Lagerstandorte und Wachstum die Vorteile, sofern Monitoring und Logging von Anfang an eingeplant werden.

## 5. Fallstudie Facebook (LA 4202)
- **1a) Verteiltes System und Entscheid von Facebook:** Ein verteiltes System besteht aus mehreren vernetzten Rechnern, die gemeinsam wie ein System auftreten. Facebook wählte es, weil Milliarden von Nutzerinteraktionen nur mit hoher Verfügbarkeit, Skalierbarkeit und tiefer Latenz (Daten nahe beim Nutzer) zu bewältigen sind.
- **1b) Herausforderungen und Lösungen:** Das Wachstum der Nutzer und Datenmengen sowie die Anforderungen an Leistung und Verfügbarkeit. Facebook löste das vor allem mit horizontaler Skalierung (mehr Server) und global verteilten Datenzentren.
- **2a) Architektur:** Eine 3-Tier- bzw. teils 4-Tier-Architektur: Anfragen laufen über Webserver, die Logdaten zu Scribe-Hadoop-Clustern weiterleiten, und strukturierte Daten liegen in MySQL. Die Hadoop-Cluster sind in Produktions- und Ad-hoc-Cluster aufgeteilt.
- **2b) Komponenten und Technologien:** Webserver (Präsentationsschicht), Hadoop mit HDFS (unstrukturierte Daten, Batch-Analysen) und MySQL (strukturierte Daten, schneller Zugriff), dazu Hive und Cloud-Computing-Ressourcen.
- **3) Lektionen:** Skalierbarkeit und Zuverlässigkeit müssen von Anfang an geplant werden, und unterschiedliche Datenarten brauchen passende Speichertechnik (Hadoop gegen MySQL). Kritisch angemerkt: Die starke Abhängigkeit von zentralen Datenzentren in den USA bleibt ein Risiko, und das System muss laufend an neue Anforderungen angepasst werden.
