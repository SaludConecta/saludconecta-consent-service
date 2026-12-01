# saludconecta-consent-service

Servicio de **Consent & Traceability** de SaludConecta. Es la autoridad de autorización del sistema y se encarga de:
- solicitudes de acceso;
- consentimientos (con event sourcing);
- acceso de emergencia;
- auditoría de accesos;
- evidencia de integridad (cadena de hashes, firma ECDSA y anclaje blockchain);
- notificaciones.

> Proyecto académico. Todos los datos son ficticios.

## Requisitos
- .NET SDK 10
- Docker (infraestructura local y Testcontainers)
- Repos clonados lado a lado (`../saludconecta-contracts/`, `../saludconecta-anchoring-contract/`)

## Ejecutar en local
```bash
(cd ../saludconecta-contracts/local-env && docker compose up -d)   # PostgreSQL + RabbitMQ
dotnet tool restore
dotnet run --project src/SaludConecta.Consent.Interfaces           # http://localhost:5102
```
En `Development` se aplican las migraciones al iniciar. Los JWT se validan con el JWKS de IAM (`http://localhost:5101/.well-known/jwks.json`), así que IAM debe estar levantado.

- Swagger UI: http://localhost:5102/swagger
- OpenAPI: http://localhost:5102/openapi/v1.json
- Health: http://localhost:5102/health

## Tests
```bash
dotnet test        # unitarias + integración (PostgreSQL y RabbitMQ reales con Testcontainers; IAM simulado)
```

## Migraciones
```bash
dotnet ef migrations add <Name> -p src/SaludConecta.Consent.Infrastructure -s src/SaludConecta.Consent.Infrastructure -o Persistence/Migrations
```

## Configuración
Variables de entorno según `../saludconecta-contracts/local-env/README.md`:

| Clave | Uso |
|---|---|
| `ConnectionStrings__Default` | Base de datos `consent_db` |
| `RabbitMq__Host/Port/Username/Password` | Broker (exchange `saludconecta.events`) |
| `Auth__Issuer/Audience/JwksUrl` | Validación de JWT emitidos por IAM |
| `Services__Iam` | URL interna de IAM |
| `ServiceClient__ClientId/ClientSecret` | Credenciales para el token de servicio |
| `Database__MigrateOnStartup` | Aplica migraciones al iniciar (activo en Development) |

Documentación completa del servicio y reglas: [AGENTS.md](AGENTS.md).
