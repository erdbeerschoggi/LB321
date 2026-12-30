# 03 Architektur

![Architektur](architektur.png)

## Komponenten und Begruendung (LZ 2.1, 2.2, 2.5)
| Komponente | Kategorie | Warum diese und keine andere? |
| --- | --- | --- |
| nginx | API-Gateway | TODO |
| RabbitMQ | Message Queue | TODO |
| SQLite je Service | Datenhaltung | TODO |

## Schnittstellen (LZ 3.3)
| Von | Nach | Art | Herausforderung |
| --- | --- | --- | --- |
| Gateway | Services | HTTP/REST | TODO |
| Services | RabbitMQ | Publish | TODO |
| RabbitMQ | EventLogService | Subscribe | TODO |

## Pub-Sub und CQRS (LZ 3.1, 1.5)
TODO

## Authentisierung und Autorisierung (LZ 3.2)
TODO warum noetig, wie umgesetzt (JWT mit Gruppen).

## Ereignisverwaltung / Event-Sourcing (LZ 2.6)
TODO Begruendung. Warum steht der EventLogService nicht im Gateway?

## Skalierung und Container (LZ 4.1, 4.2)
TODO horizontal gegen vertikal, Vorteile von Docker.
