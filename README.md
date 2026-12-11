# LB321 – Confiseur Zuckerer (Microservices)

**Autor:** TODO Name | **Klasse:** TODO | **Datum:** TODO

Verteiltes System als Ersatz für die alte PHP-Lagerverwaltung der Confiseur Zuckerer: API-Gateway (nginx), Message Queue (RabbitMQ) und fünf Services (Article, Auth, Client, Order, EventLog) in .NET 8, alles in Docker Compose.

## Starten
```
cd docker
copy .env.example .env      (Windows)   bzw.   cp .env.example .env
# in .env JWTSECRET setzen (mind. 32 Zeichen)
docker compose up --build
```

| Adresse | Was |
| --- | --- |
| http://localhost:8000 | API-Gateway (einziger Eingang) |
| http://localhost:8000/api/ArticleService/swagger/index.html | Swagger (analog Auth-, Client-, OrderService) |
| http://localhost:8001 | RabbitMQ-Oberfläche (guest / guest) |
| http://localhost:8015 | EventLogService (nur für die Entwicklung, nicht im Gateway) |

Test-Logins: `docker/AuthService-data/users.json` (Passwörter vor der Abgabe ändern).
Gesamttest: `docker/smoke-test.ps1`.

## Projektstruktur
- `src/Warehouse/`: WarehouseShared (JWT, MQ, Logging), ArticleService, AuthService, ClientService, OrderService, EventLogService, ETL, ServiceTests
- `docker/`: docker-compose.yml, ApiGateway (nginx), Daten-Ordner der Services
- `docs/`: Dokumentation und Beleg zum Bewertungsraster (01 bis 06)

## Tests
```
cd src/Warehouse
dotnet test
```

## ETL
Siehe `docs/02_Migration.md`, Abschnitt 6.

## KI-Nutzung
TODO: Wahrheitsgetreu angeben, wofür KI verwendet wurde (z. B. «Claude (Anthropic): Entwürfe für Code und Dokumentation sowie Hilfe bei Fehlersuche. Alles wurde selbst gebaut, getestet und verstanden.»). Nur eintragen, was stimmt.
