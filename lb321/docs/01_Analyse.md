# 01 Analyse

## 1. Antworten zur alten App (LA 4204)
Datenbasis: Nachbau des Altsystems mit erfundenen Testdaten, nicht das Originalsystem.

- **Datenobjekte:** Artikel, Artikelkategorien, Kunden, Bestellungen mit Bestellpositionen, Lagerbestand und Warenhäuser.
- **Kategorien:** Clothing, Chocolates, Cookies, Pastries.
- **Was passiert mit dem Lagerbestand bei Open → Processed?** Nichts. Beim Statuswechsel wird nur der Status der Bestellung gespeichert, der Lagerbestand wird nicht abgebucht. Codestelle im Nachbau: `orders_master_detail.php`, Zeilen 7–17 (`UPDATE Orders` ohne Änderung an der Tabelle `Stock`). Das Formular, das den Wechsel auslöst, steht etwa in den Zeilen 30–35. Das neue System muss diesen Mangel beheben (siehe 02_Migration.md, Abschnitt 3).
- **Warenhäuser:** Zurich1, Zurich2, Hauptlager (Baden), Zentrallager Asien, Zentrallager Nordamerika.
- **Zuordnung Artikel zu Bestellung in der DB:** Über die Zwischentabelle `OrderDetails` (n:m-Beziehung zwischen Orders und Articles, inklusive Menge).
- **DB-Benutzer im PHP-Code:** `pw_checker` (nur Login) und `warehouse_admin` (alles andere). Die Zugangsdaten stehen im Klartext im Quellcode. Das ist ein Sicherheitsproblem, das wir im neuen System mit Umgebungsvariablen und JWT vermeiden.

## 2. Architekturen im Vergleich (LZ 1.1, 1.3, 1.8)
| Architektur | Aufbau | Passt zu Zuckerer, weil / weil nicht |
| --- | --- | --- |
| Monolith | TODO | TODO |
| Client-Server | TODO | TODO |
| Microservices | TODO | TODO |

## 3. Vor- und Nachteile verteilter Systeme, analysiert (LZ 1.2)
| Aspekt | Vorteil | Nachteil | Bedeutung fuer Zuckerer |
| --- | --- | --- | --- |
| Skalierung | TODO | TODO | TODO |
| Ausfallsicherheit | TODO | TODO | TODO |
| Datenkonsistenz | TODO | TODO | TODO |
| Betrieb | TODO | TODO | TODO |
| Entwicklung (LZ 2.4) | TODO | TODO | TODO |

## 4. Bewertung gegenueber zentralisiertem System (LZ 1.6)
TODO 3 bis 5 Saetze mit eigener Begruendung.

## 5. Fallstudie Facebook (LA 4202)
TODO Antworten 1a, 1b, 2a, 2b, 3 in je 1 bis 2 Saetzen.
