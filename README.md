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

### Anclaje blockchain en local
El job `BlockchainAnchoringJob` corre a las 00:10 UTC y ancla el día anterior. Para la demo, en `Development`, `POST /dev/anchoring/run?date=YYYY-MM-DD` ejecuta el anclaje en el momento. Necesita un token válido; si se omite `date`, ancla el día UTC actual. El contrato acepta una sola raíz por día, así que las entradas que se escriban después en ese mismo día quedan como `MATCH_PENDING_ANCHOR`.

```bash
(cd ../saludconecta-contracts/local-env && docker compose --profile blockchain up -d)   # nodo Hardhat + despliegue
export Anchoring__RpcUrl=http://localhost:8545
export Anchoring__DeploymentFile=../../../saludconecta-anchoring-contract/deployments/localhost.json   # relativo a src/SaludConecta.Consent.Interfaces
export Anchoring__PrivateKey=<clave de la cuenta "anchorer">   # en local: cuenta #0 de prueba de Hardhat (ver docker-compose.yml)
```
Si `Anchoring__*` no está configurado, el job no se registra: las entradas se verifican como `MATCH_PENDING_ANCHOR` y `/dev/anchoring/run` responde 503.

## Tests
```bash
dotnet test        # unitarias + integración (PostgreSQL y RabbitMQ reales con Testcontainers; IAM, FCM y la red simulados)
```
`HardhatAnchoringLedgerTests` prueba el adaptador Nethereum contra un nodo Hardhat real. Se omite si no hay un nodo en `HARDHAT_RPC_URL` (por defecto `http://127.0.0.1:8545`; se puede levantar con `npx hardhat node` en `../saludconecta-anchoring-contract`).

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
| `Evidence__SigningKeyPath` | Clave ECDSA P-256 (PEM) que firma la evidencia. En Development, si está vacía, se genera una clave local en `keys/` |
| `Anchoring__RpcUrl/DeploymentFile/PrivateKey` | Nodo JSON-RPC, `deployments/localhost.json` (dirección y ABI) y clave de la cuenta "anchorer" |
| `Anchoring__Enabled/RunAtUtc` | Job diario de anclaje (por defecto, activo a las `00:10` UTC) |
| `Firebase__CredentialsPath` | Cuenta de servicio de FCM. Vacío: no se envía push y solo se usa la bandeja |
| `Notifications__EmergencyOveruseThreshold/WindowHours` | Aviso de uso excesivo del acceso de emergencia (por defecto, más de 3 usos en 24 h) |
| `Consumers__Enabled`, `Outbox__DispatcherEnabled` | Consumo y publicación de eventos en RabbitMQ |

Documentación completa del servicio y reglas: [AGENTS.md](AGENTS.md).
