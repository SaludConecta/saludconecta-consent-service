# AGENTS.md: saludconecta-consent-service (Consent & Traceability)

## Contexto del proyecto
SaludConecta es una capa de interoperabilidad clínica para la red del MINSA. Lee información de los sistemas de historia clínica (SIHCE) mediante HL7 FHIR en modo solo lectura y la presenta a profesionales autorizados (portal web) y a pacientes (app móvil). El paciente controla quién accede mediante consentimientos, y todo acceso queda auditado con evidencia verificable.

Es un proyecto académico (curso Arquitecturas Emergentes, UPC) que se desarrolla **como si fuera real**. El entregable es un **MVP demostrable**: las fuentes FHIR son servidores simulados y **todos los datos son ficticios**.

Arquitectura: 5 microservicios .NET (uno por bounded context), cada uno con su **propia base de datos PostgreSQL**, comunicados por REST (síncrono) y eventos en RabbitMQ con patrón Outbox (asíncrono), detrás de un API Gateway (YARP).

| Servicio | Responsabilidad |
|---|---|
| `saludconecta-iam-service` | Cuentas, sesiones, roles, establecimientos, emisión de JWT |
| `saludconecta-consent-service` | Solicitudes de acceso, consentimientos (event sourcing), acceso de emergencia, auditoría de accesos, cadena de hashes, anclaje blockchain, notificaciones |
| `saludconecta-integration-service` | Conectores FHIR, normalización, ODS por red, hash por recurso, documentos |
| `saludconecta-consultation-service` | Búsqueda de pacientes, resumen, historial, resultados y tendencias, documentos y referencias, asistente de IA, glosario |
| `saludconecta-alerts-service` | Reglas de inconsistencia, alertas priorizadas, revisión profesional |
| `saludconecta-api-gateway` | Enrutamiento, validación de JWT, rate limiting, CORS |
| `saludconecta-anchoring-contract` | Contrato Solidity de anclaje de hashes raíz (Hardhat) |
| `saludconecta-web-app` | Portal Clínico Web (Angular) para profesionales y administradores |
| `saludconecta-mobile-app` | App del paciente (Flutter, Android) |
| `saludconecta-contracts` | **Fuente de verdad compartida**: OpenAPI, eventos, features Gherkin, inventario de pantallas, datos semilla y entorno local (Docker Compose) |

Todos los repos se clonan lado a lado en una misma carpeta; los contratos están en `../saludconecta-contracts/`.

## Este servicio
**Consent & Traceability (C&T)** es un dominio core. Es la **autoridad de autorización** del sistema. Le corresponde:
- solicitudes de acceso con justificación clínica;
- otorgamiento, denegación, revocación y vencimiento de consentimientos;
- acceso de emergencia (*break-the-glass*);
- registro de accesos a información clínica;
- evidencia de integridad (hash encadenado, firma y anclaje blockchain);
- notificaciones a pacientes, profesionales y administradores.

**No le corresponde** autenticar usuarios (eso es IAM) ni almacenar o mostrar datos clínicos.

Trazabilidad: EP002, EP007 · US007–US012, US027–US029, US035 · TS003, TS004, TS016, TS017, TS021 · RF-06, RF-16, RF-17, RF-19, RF-20, RF-22.

## Modelo de dominio
- **`AccessRequest`** (aggregate root): profesional, establecimiento, paciente, `Purpose` (`CONSULTATION` | `REFERRAL`), `Scope` (categorías: `ALLERGIES`, `CONDITIONS`, `MEDICATIONS`, `OBSERVATIONS`, `ENCOUNTERS`, `DOCUMENTS`), `ValidityPeriod` solicitado, `AccessJustification` (obligatoria), `AccessRequestStatus` (`PENDING`, `GRANTED`, `DENIED`, `EXPIRED`).
- **`Consent`** (aggregate root, **event sourcing**): su estado se deriva de `consent_events` (`ConsentGranted`, `ConsentRevoked`, `ConsentExpired`). Se mantiene una proyección de lectura en `consents`. `ConsentStatus`: `ACTIVE`, `EXPIRED`, `REVOKED`; el estado "por vencer" lo calcula el cliente (menos de 48 h).
- **`EmergencyAccess`** (aggregate root): profesional, paciente, motivo, justificación, inicio, fin (+24 h), alcance fijo (`ALLERGIES`, `CONDITIONS`, `MEDICATIONS`, `OBSERVATIONS`), `ReviewStatus` (`PENDING`, `JUSTIFIED`, `NOT_JUSTIFIED`), observación del revisor.
- **`AccessRecord`**: quién (profesional o paciente), paciente, establecimiento, recurso (`ResourceReference`, sin contenido clínico), momento, base legal (`CONSENT` + consentId | `EMERGENCY` + emergencyAccessId | `OWNER`).
- **`EvidenceEntry`**: sujeto (`CONSENT_EVENT` | `ACCESS_RECORD`) e id, `contentHash`, `previousHash`, `signature`, `chainKey`, número de secuencia, `anchorId` (nulo hasta que se ancla).
- **`Anchor`**: periodo (día UTC), raíz Merkle, salt (privado), hash de la transacción, estado (`PENDING`, `ANCHORED`, `FAILED`).
- **`Notification`**: destinatario, tipo, referencia, leída/no leída, fecha. **`DeviceRegistration`**: cuenta y token FCM.

## Reglas de negocio
### Consentimiento
- Sin justificación clínica, la solicitud se rechaza (US007 E02).
- Solo el paciente titular puede otorgar, denegar o revocar. Una revocación repetida no genera otro evento (409 o respuesta idempotente).
- El cambio de estado y su evento se guardan en **la misma transacción** (TS004).
- La autorización (`authorizations/check`) concede solo las categorías incluidas en el `Scope` y dentro del `ValidityPeriod` (TS003).
- Un profesional desactivado (`ProfessionalDeactivatedEvent`) deja de ser autorizado de inmediato.

### Acceso de emergencia (decisión del equipo)
- Solo lo usa el rol `PROFESSIONAL`. Exige motivo, justificación y **reautenticación** (se valida la contraseña contra IAM).
- Alcance fijo: alergias, diagnósticos, medicamentos y últimos resultados. No incluye documentos ni el historial completo.
- Dura **24 h** y no se renueva; para extenderlo hace falta un nuevo acceso con su propia justificación.
- Se notifica de inmediato al paciente y a los administradores del establecimiento. El administrador lo revisa después (`JUSTIFIED` / `NOT_JUSTIFIED`).
- Si un profesional supera **3 usos en 24 h**, se notifica al administrador (valor configurable).
- Funciona aunque el paciente no tenga cuenta en SaludConecta.

### Auditoría e integridad
- Todo acceso clínico autorizado se registra **antes** de entregar los datos. Si el registro falla, el servicio consumidor rechaza la consulta (TS016 E02).
- Cada evento de consentimiento y cada registro de acceso genera una `EvidenceEntry`:
  - `contentHash = SHA-256(JCS(contenido mínimo))`, con JSON canónico según RFC 8785.
  - `previousHash` = hash de la entrada anterior de la **misma cadena**.
  - La firma es **ECDSA P-256**; la clave se lee de `Evidence__SigningKeyPath` (en Development, si está vacío, se genera una clave local; en producción, de un KMS).
- Cadena por **paciente** (`chainKey = patientId`) para no bloquear escrituras concurrentes. (Decisión técnica abierta en el informe; usar esta opción salvo que se indique lo contrario.)
- `BlockchainAnchoringJob` (diario, 00:10 UTC):
  1. Toma las entradas del día anterior.
  2. Ordena las hojas por `(chainKey, sequence)`. Cada hoja es `SHA-256(JCS(enlace firmado))`, es decir, cubre `chainKey`, `sequence`, `subjectType`, `subjectId`, `contentHash` y `previousHash` (así el anclaje también detecta reordenamientos o reencadenamientos).
  3. Calcula la raíz Merkle (SHA-256; si el número de hojas es impar, duplica la última).
  4. Combina la raíz con un salt aleatorio: `root = SHA-256(merkleRoot || salt)`.
  5. Llama a `anchor(periodId, root)` del contrato mediante **Nethereum** (JSON-RPC). La dirección y el ABI se leen de `Anchoring__DeploymentFile` (`deployments/localhost.json` del repo del contrato).
  
  Para la demo hay un endpoint de desarrollo `POST /dev/anchoring/run` (solo en Development) que ejecuta el anclaje en el momento.
  
  En la red solo se publica el `root`.
- La verificación (`/verify`) recalcula el hash, valida la firma y el encadenamiento y, si la entrada ya fue anclada, reconstruye la prueba Merkle y compara con la raíz on-chain. Resultados posibles:
  - `MATCH_ANCHORED` (con fecha de anclaje);
  - `MATCH_PENDING_ANCHOR`;
  - `MISMATCH`;
  - `UNVERIFIABLE`.

### Notificaciones (módulo interno)
| Evento | Destinatario | Canal |
|---|---|---|
| `AccessRequestedEvent` | Paciente | Bandeja + push |
| `ConsentGranted` / `Denied` / `Revoked` | Profesional | Bandeja |
| `EmergencyAccessGrantedEvent` | Paciente + administradores | Bandeja (+ push al paciente) |
| `AlertGeneratedEvent` (prioridad alta, desde Alerts) | Profesionales con consentimiento vigente sobre el paciente | Bandeja |

El push se envía con **Firebase Cloud Messaging** (Admin SDK). Si `Firebase__CredentialsPath` está vacío, el push se omite y solo se usa la bandeja. La web consulta `unread-count` por polling.

## Contrato
### Endpoints públicos
| Método | Ruta | Rol | US |
|---|---|---|---|
| POST | `/api/v1/access-requests` | PROFESSIONAL | US007 |
| GET | `/api/v1/access-requests?patientId=&status=` | PROFESSIONAL | US007, US012 |
| GET | `/api/v1/access-requests/{requestId}` | PROFESSIONAL, PATIENT | US007, US008 |
| GET | `/api/v1/me/access-requests?status=` | PATIENT | US008 |
| POST | `/api/v1/access-requests/{requestId}/grant` | PATIENT | US008 |
| POST | `/api/v1/access-requests/{requestId}/deny` | PATIENT | US008 |
| GET | `/api/v1/me/consents?status=` | PATIENT | US009 |
| GET | `/api/v1/me/consents/{consentId}` | PATIENT | US009 |
| GET | `/api/v1/me/consents/{consentId}/history` | PATIENT | US011 |
| POST | `/api/v1/consents/{consentId}/revoke` | PATIENT | US010 |
| GET | `/api/v1/patients/{patientId}/authorization-status` | PROFESSIONAL | US015 (cabecera del paciente) |
| POST | `/api/v1/emergency-accesses` | PROFESSIONAL | US035 |
| GET | `/api/v1/emergency-accesses?reviewStatus=` | ADMIN | TS021 |
| POST | `/api/v1/emergency-accesses/{emergencyAccessId}/review` | ADMIN | TS021 |
| GET | `/api/v1/me/access-records?from=&to=&establishmentId=` | PATIENT | US027 |
| GET | `/api/v1/me/access-records/{recordId}` | PATIENT | US028 |
| POST | `/api/v1/me/access-records/{recordId}/verify` | PATIENT | US029 |
| POST | `/api/v1/me/consent-events/{eventId}/verify` | PATIENT | US029 |
| GET | `/api/v1/notifications?unread=` | Autenticado | US012 |
| GET | `/api/v1/notifications/unread-count` | Autenticado | US012 |
| POST | `/api/v1/notifications/{notificationId}/read` | Autenticado | US012 |
| PUT | `/api/v1/me/devices/{deviceToken}` | PATIENT | US012 |
| DELETE | `/api/v1/me/devices/{deviceToken}` | PATIENT | US012 |

### Endpoints internos
| Método | Ruta | Consumidor | Propósito |
|---|---|---|---|
| POST | `/internal/v1/authorizations/check` | CI, CCC, A&I | Entrada: `actorId`, `role`, `patientId`, `category`, `purpose`. Salida: `GRANTED`/`DENIED`, base legal y alcance |
| POST | `/internal/v1/access-records` | CI, CCC, A&I | Registra el acceso y su evidencia; responde solo cuando el registro está confirmado |

### Dependencias
- IAM: `GET /internal/v1/users/{userId}` (nombres para mostrar) y `POST /internal/v1/credentials/verify` (reautenticación para el acceso de emergencia).

### Eventos
- **Publica:** `AccessRequestedEvent`, `ConsentGrantedEvent`, `ConsentDeniedEvent`, `ConsentRevokedEvent`, `ConsentExpiredEvent`, `EmergencyAccessGrantedEvent`, `AccessRecordedEvent`.
- **Consume:** `ProfessionalDeactivatedEvent` (IAM) y `AlertGeneratedEvent` (Alerts).

## Tablas
`access_requests`, `consent_events` (event store, solo inserción), `consents` (proyección), `emergency_accesses`, `access_records` (solo inserción), `evidence_entries` (solo inserción), `anchors`, `notifications`, `device_registrations`, `outbox_messages`, `inbox_messages`.
Las tablas de solo inserción no tienen `UPDATE` ni `DELETE` para el usuario de la aplicación (se controla con permisos de PostgreSQL).

## Documentos de referencia (en `../saludconecta-contracts/`)
Léelos antes de implementar. Son la fuente de verdad; este archivo solo los resume.

| Archivo | Para qué |
|---|---|
| `openapi/consent-service.yaml` | **Tu contrato**: impleméntalo tal cual |
| `openapi/iam-service.yaml` | Contrato que consumes (solo lectura) |
| `events/events.md` | Sobre, routing keys y payloads de eventos |
| `features/consent-traceability.feature` | Escenarios de aceptación: cada uno debe tener al menos un test |
| `seed/` y `local-env/README.md` | Datos demo, puertos y convención de configuración |

## Stack
- C# / **.NET 10 (LTS)**, ASP.NET Core Web API con controllers.
- **EF Core + Npgsql**, PostgreSQL 16 (base de datos propia de este servicio). Migraciones con `dotnet ef`.
- **RabbitMQ** con el cliente oficial `RabbitMQ.Client` y patrón **Outbox** propio. No se usan MediatR ni MassTransit (licencia).
- OpenAPI con `Microsoft.AspNetCore.OpenApi`, UI en `/swagger`.
- Tests: **xUnit + Moq** (unitarias) y **Testcontainers** (integración con PostgreSQL y RabbitMQ reales).
- Errores en formato **ProblemDetails (RFC 9457)**.
- Logging estructurado con `ILogger` y `correlationId` (cabecera `X-Correlation-Id`, propagada en llamadas y eventos).

## Estructura (Clean Architecture)
```
src/
  SaludConecta.Consent.Domain/          # Agregados, entidades, value objects, enums, eventos de dominio, interfaces de repositorio. Sin dependencias externas.
  SaludConecta.Consent.Application/     # Commands, Queries, Handlers, puertos (interfaces) hacia infraestructura. Sin HTTP ni EF.
  SaludConecta.Consent.Infrastructure/  # EF Core (DbContext, configuraciones, repositorios), Outbox, consumidores RabbitMQ, clientes HTTP, adaptadores.
  SaludConecta.Consent.Interfaces/      # API: Controllers, Resources (DTO), Assemblers, Program.cs, middlewares.
tests/
  SaludConecta.Consent.UnitTests/
  SaludConecta.Consent.IntegrationTests/
Dockerfile                            # multi-stage, expone 8080 (lo usa el perfil "apps" de local-env)
```
Reglas de dependencia: `Domain` ← `Application` ← `Infrastructure` / `Interfaces`. Domain no referencia a nadie. Application no contiene lógica HTTP. Los controllers solo traducen (Resource → Command/Query → Resource) y delegan.

Patrón de casos de uso (sin librería): `ICommandHandler<TCommand, TResult>` y `IQueryHandler<TQuery, TResult>` propios, registrados por inyección de dependencias.

## Comandos
```bash
(cd ../saludconecta-contracts/local-env && docker compose up -d)   # infraestructura compartida + nodo Hardhat (desde `saludconecta-anchoring-contract`)
dotnet restore
dotnet build
dotnet test                               # unitarias + integración (requiere Docker para Testcontainers)
dotnet ef migrations add <Name> -p src/SaludConecta.Consent.Infrastructure -s src/SaludConecta.Consent.Interfaces
dotnet run --project src/SaludConecta.Consent.Interfaces
```
Configuración por variables de entorno, siguiendo la convención de `../saludconecta-contracts/local-env/README.md` (`ConnectionStrings__Default`, `RabbitMq__*`, `Auth__*`, `Services__*`, `ServiceClient__*`). `appsettings.Development.json` solo lleva valores locales ficticios que apuntan a `localhost`. Puerto local: **5102** (en Docker, 8080).

## Autenticación y autorización (contrato común)
- JWT firmado con **RS256** por IAM. Los servicios lo validan con las claves de `GET <IAM_BASE_URL>/.well-known/jwks.json` (issuer `saludconecta-iam`, audience `saludconecta-api`).
- Claims: `sub` (accountId), `role` (`PATIENT` | `PROFESSIONAL` | `ADMIN`), `establishmentId` (solo profesionales y administradores), `patientId` (solo pacientes), `sid` (sessionId).
- Access token de 10 min y refresh token de 8 h (rotativo).
- El Gateway valida el JWT, pero **cada servicio lo vuelve a validar** (defensa en profundidad).
- Rol `PATIENT`: solo puede consultar recursos con su propio `patientId` (titularidad).
- Rol `PROFESSIONAL`: requiere un consentimiento vigente o un acceso de emergencia vigente sobre el paciente (lo decide C&T).
- Rol `ADMIN`: gestiona el personal y revisa los accesos de emergencia; **no** ve datos clínicos.
- Llamadas internas (`/internal/v1/*`): token de servicio (client credentials emitido por IAM, claim `role=SERVICE`). El Gateway nunca expone `/internal`.

## Reglas que nunca se rompen
1. **Ningún dato clínico se entrega sin autorización y auditoría confirmadas.** Antes de responder con información clínica se llama a `POST /internal/v1/authorizations/check` y a `POST /internal/v1/access-records` (Consent & Traceability). Si la auditoría falla, la consulta se rechaza. Una sesión válida **no** reemplaza esta verificación.
2. **"No disponible" no significa ausencia clínica.** Si una fuente no respondió o no hay datos, se informa "Información no disponible", nunca "Sin alergias" o similar. La cobertura parcial se marca como `PARTIAL`.
3. **Los registros de origen nunca se modifican.** SaludConecta solo lee FHIR; las observaciones y revisiones se guardan aparte.
4. **El asistente de IA no diagnostica ni recomienda tratamientos.** Solo localiza datos autorizados y explica términos del glosario.
5. **Los datos clínicos nunca se escriben en logs**, eventos ni mensajes de error. En los logs solo van identificadores y el `correlationId`.
6. **Ningún servicio accede a la base de datos de otro.** Solo se usan sus APIs o eventos.
7. **Solo datos ficticios.** No se suben secretos, credenciales ni datos reales al repositorio.

## Formato de eventos (RabbitMQ)
Exchange `saludconecta.events` (tipo topic). Routing key = nombre del evento en kebab-case (`consent-granted`). Cola por consumidor: `<servicio>.<evento>`.
```json
{ "eventId": "uuid", "eventType": "ConsentGrantedEvent", "version": 1,
  "occurredAt": "2026-12-01T15:00:00Z", "correlationId": "uuid",
  "producer": "consent-service", "payload": { } }
```
El `payload` solo lleva identificadores y metadatos, **nunca datos clínicos**. Para cambiar un evento se crea una nueva `version`; no se rompe la anterior.

## Convenciones de código (cap. VII, 7.1.3 del informe)
- Todo el código, rutas, tablas y commits en **inglés**. Textos para el usuario y documentación funcional en español.
- Nombres de clases y métodos públicos en PascalCase; interfaces con `I`; campos privados en `_camelCase`; métodos asíncronos con sufijo `Async`.
- Sufijos: `Controller`, `Resource` (DTO HTTP), `Command`, `Query`, `CommandHandler`, `QueryHandler`, `Repository`, `Event` (sustantivo + verbo en pasado: `ConsentGrantedEvent`).
- Tablas y columnas en `snake_case`.
- No se usan abreviaturas ambiguas (`cmd`, `svc`, `mgr`, `dataObj`).
- Los eventos de integración se publican **solo** mediante la Outbox (tabla `outbox_messages`, en la misma transacción que el cambio). Ningún handler publica directamente en RabbitMQ.
- Los consumidores son **idempotentes**: tabla `inbox_messages` con el `eventId` procesado.
- Códigos HTTP: 200, 201, 204, 400 (validación), 401 (sin autenticar), 403 (sin permiso o consentimiento), 404, 409 (conflicto de estado), 503 (fuente FHIR o IA no disponible).
- Tests: clase `<Clase>Tests`, método `Should_<Resultado>_When_<Condición>`. Las pruebas unitarias no usan base de datos ni servicios reales.

## Git y flujo de trabajo
- **GitFlow**: `main`, `develop`, `feature/<id>-<descripcion>` (ej. `feature/US008-consent-grant`), `release/<semver>`, `hotfix/<descripcion>`. Las ramas feature se crean desde `develop`.
- **Conventional Commits** en inglés: `feat(consent): add revoke endpoint`. No se aceptan mensajes como "cambios" o "update".
- Toda integración a `develop` o `main` es por pull request, con build y tests en verde en GitHub Actions.

## Definición de terminado
- [ ] Cumple los escenarios de la US/TS en `../saludconecta-contracts/features/`.
- [ ] Respeta exactamente `../saludconecta-contracts/openapi/` y `events/events.md` (nombres, tipos, códigos HTTP).
- [ ] Tiene tests unitarios del dominio y de los handlers, y un test de integración del endpoint.
- [ ] No hay datos clínicos en logs ni secretos en el código.
- [ ] `dotnet build` y `dotnet test` pasan sin advertencias nuevas.

## Lo que el agente NO debe hacer
- **Editar `../saludconecta-contracts/`.** Si el contrato no alcanza o tiene un error, detente y descríbelo; el equipo lo cambia allí.
- Implementar rutas, campos o eventos que no estén en el contrato.
- Acceder a la base de datos de otro servicio o duplicar sus reglas de negocio.
- Agregar dependencias con licencia comercial o no revisada.
- Inventar campos que no existen en el contrato o en el informe. Ante una duda de negocio, **preguntar** en vez de suponer.
- Desactivar validaciones de seguridad, auditoría o integridad para que un test pase.
