# Redis Caching Performance Experiment

## About the Project

This project investigates the impact of Redis caching on the performance of a catalogue API for a mini streaming application (10,000 generated films, dummy data only).

The application has two configurations. The first runs without caching, while the second uses Redis to cache catalogue data (cache-aside, with a fallback to the database when Redis is unavailable). The goal is to compare both configurations and determine whether caching improves performance enough to justify the additional complexity.

The experiment focuses on response times, throughput, behaviour under load, and what happens when Redis becomes unavailable. Since December 2026 the application also has a login with a private favourites list, which is used for authenticated security tests.

This is an individual study project (Fontys, Complex Software Systems). It is not a production system.

## Technologies

- C# and .NET 10
- ASP.NET Core, Razor Pages and ASP.NET Core Identity
- PostgreSQL 17
- Redis 7
- Entity Framework Core
- xUnit and Testcontainers
- Docker and Docker Compose
- Kubernetes (Docker Desktop)
- GitHub Actions, CodeQL, Dependabot and OWASP ZAP
- k6

## Requirements

Before running the application, make sure you have installed:

- [Docker Desktop](https://www.docker.com/products/docker-desktop/)
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- [k6](https://grafana.com/docs/k6/latest/set-up/install-k6/)

Docker Desktop must be running before starting the application or running integration tests that use Testcontainers.

## Getting Started

### 1. Clone the Repository

```bash
git clone https://github.com/Jordib2/CatalogExperiment.git
cd CatalogExperiment
```

### 2. Set the Database Password

The database password is not stored in the repository. Docker Compose refuses to start without it. Copy the example file and choose your own password:

```cmd
copy .env.example .env
```

Then open `.env` and replace `change-me` with a password of your own. The file `.env` is ignored by Git.

PostgreSQL stores the password in its data volume the first time it starts. If you change the password later, remove the old volume, otherwise the API cannot log in to the database:

```bash
docker compose down -v
```

This also deletes the data in the database, including registered users.

### 3. Start the Application

Run the following command from the project root:

```bash
docker compose up --build
```

This builds the application and starts the API, PostgreSQL and Redis. The API and Redis are also reachable on `localhost` (the override file `docker-compose.override.yml` publishes the PostgreSQL and Redis ports for local use only).

To stop the application, run:

```bash
docker compose down
```

## Running Without Caching

To run the application without Redis caching, open Windows Command Prompt and execute:

```cmd
set CACHING_ENABLED=false
docker compose up --build
```

This sets the caching environment variable for the current Command Prompt session. `docker-compose.yml` passes it to the application (`Caching__Enabled`, default `true`).

Use the same test scenarios for both configurations to make the results easier to compare.

## Application Endpoints

Once the application is running, you can access the following endpoints:

| Description | URL |
|---|---|
| Frontend | http://localhost:8080/ |
| Catalogue API | http://localhost:8080/api/catalogue?page=1&pageSize=20&genre=Drama |
| Health check | http://localhost:8080/health |
| Liveness check (no dependencies) | http://localhost:8080/health/live |
| Register / log in | http://localhost:8080/Account/Register, http://localhost:8080/Account/Login |
| Favourites (login required) | http://localhost:8080/Favorites |
| Favourites API (login required, otherwise 401) | http://localhost:8080/api/favorites |

The catalogue API supports pagination and filtering by genre and is public. Favourites are private per user.

## Login and Favourites

Users can register with an e-mail address and a password of at least 12 characters (with a digit, a lowercase and an uppercase letter). After 5 wrong passwords an account is locked for 5 minutes. The login cookie is `HttpOnly` and `SameSite=Lax`; the data protection keys are stored in the database so that all Kubernetes replicas accept the same login.

For tests and security scans a user can be created at startup by setting both `SeedUser__Email` and `SeedUser__Password` as environment variables. Without these variables no user is created, and no password is stored in the repository.

## Running the Tests

Run the complete test suite from the project root:

```bash
dotnet test CatalogExperiment.slnx
```

The solution contains unit tests (`CatalogExperiment.Services.Tests`) and integration and end-to-end tests (`CatalogExperiment.Api.Tests`). The end-to-end tests also cover the login (401 without login, wrong password, lockout, a private favourites list per user) and the security headers.

Integration tests use Testcontainers to start real PostgreSQL and Redis instances. Docker must therefore be running when these tests are executed locally.

If a test fails after you changed code in another project, run `dotnet test CatalogExperiment.slnx --no-incremental` to force a full rebuild.

The GitHub Actions pipeline also collects code coverage and checks that line coverage reaches at least 70%.

## Performance Testing

The project uses k6 to measure performance. The scripts are in the `k6` directory.

| File | Purpose |
|---|---|
| `load.js` | Load test with a choice of scenario: `steady_load` (default, 100 users for 1 minute), `ramping_load`, `fixed_rate` and `smoke` |
| `fixed.js` | Fixed number of requests per second (set `RATE`), used to find where the thresholds fail |
| `arrival.js` | Ramping request rate up to 8,000 requests per second, stops when the thresholds fail |
| `smoke.js` | Quick check that the system works (1 user, 30 seconds) |
| `k6-job.yaml` | Runs k6 as a Kubernetes Job inside the cluster |

The thresholds in `load.js` are: P95 under 100 ms, P99 under 250 ms and less than 1% failed requests.

### Run the Tests

Open Windows Command Prompt and navigate to the k6 directory:

```cmd
cd k6
set BASE_URL=http://localhost:8080
set VUS=100
k6 run load.js
```

Other scenarios and rates:

```cmd
set SCENARIO=fixed_rate
set RATE=2000
k6 run load.js
k6 run fixed.js
```

Run the same scenarios with caching enabled and disabled. Keep the workload and test conditions as consistent as possible. Save the results so they can be used to compare response times, throughput and application behaviour.

### Redis outage

The fallback to the database was checked by hand: stop Redis during a load test (`docker compose stop redis`) and start it again (`docker compose start redis`). A scripted, recorded outage test under heavy load does not exist yet (see Limitations).

## Kubernetes

The manifest `k8s/catalog.yaml` runs the stack on a local Kubernetes cluster (Docker Desktop): the API with 3 replicas, PostgreSQL and Redis, in the namespace `catalog`. The API pods run as a non-root user with a read-only root file system, have separate liveness (`/health/live`) and readiness (`/health`) probes, resource limits and a PodDisruptionBudget.

```cmd
docker build -t catalogexperiment-api:latest .
kubectl create namespace catalog
kubectl create secret generic db-secret -n catalog --from-literal=POSTGRES_PASSWORD=<your-password>
kubectl apply -f k8s/catalog.yaml
```

The first `apply` may print a warning that the namespace already exists; that is harmless. The API is then available on http://localhost:8081. PostgreSQL uses an `emptyDir`, so its data is lost when the pod is replaced. The NetworkPolicies in the file are not enforced on Docker Desktop.

To run k6 inside the cluster, use `k6/k6-job.yaml` (the script is mounted from a ConfigMap, see the comments in the file).

## CI/CD Pipeline

GitHub Actions builds the application, runs the automated tests and scans, and verifies the deployment configuration. There are six workflow files in `.github/workflows/`, and Dependabot keeps the dependencies up to date.

| Workflow | Description | Trigger |
|---|---|---|
| `ci.yml` | Docker build, unit tests, integration tests with code coverage, end-to-end tests; then a deployment check that starts the Docker Compose stack and checks health and the API | Pushes and pull requests (the deployment check only after a push to `main`) |
| `security.yml` | Dependency scan (hard gate), secret scan (gitleaks) and container image scan | Pushes, pull requests and weekly |
| `codeql.yml` | CodeQL code scanning of the C# code | Pushes to `main`, pull requests and weekly |
| `zap.yml` | Authenticated OWASP ZAP scan: logs in with a random test user, then spiders and passively scans the application; the active scan only runs outside pull requests | Pull requests, weekly and manually |
| `performance.yml` | k6 performance tests with a choice of test, cache on or off and number of users; results are uploaded as artifacts | Manually and weekly |
| `dora.yml` | DORA metrics (deployment frequency, lead time for changes, change failure rate) from the run and pull request history | Manually and weekly |

The `main` branch is protected: changes go through a pull request and seven required status checks must pass. The ZAP, CodeQL and performance workflows are not required checks.

All workflows create a random, masked database password for each run, so no secret is stored in the repository.

### Deployment Check

The deployment check starts the application stack on a temporary GitHub Actions runner and checks whether the application becomes healthy and the catalogue API responds correctly. It does not deploy the application to a permanent public server.

## Security

- `SECURITY.md` explains how to report a vulnerability (GitHub private vulnerability reporting).
- Security headers on every response: `X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy` and a Content-Security-Policy.
- The latest authenticated ZAP scan reported no High alerts. It still reports 4 Medium alerts, all about the Content-Security-Policy (inline scripts and styles are allowed) and missing Subresource Integrity attributes.
- Known gaps: Redis has no password, there is no rate limiting and no HTTPS, and the active ZAP scan has not been run yet. This is accepted for a local experiment with dummy data and is not suitable for a real deployment.

## Performance Results

The following results were recorded on a local machine using 100 virtual users and three runs per configuration (Docker Compose).

| Configuration | P95 Response Time | Throughput |
|---|---:|---:|
| Without Redis caching | Approximately 141 ms | Approximately 1,170 requests/s |
| With Redis caching | Approximately 30 ms | Approximately 5,250 requests/s |

A repeat series on another day was slower overall, but the cache still gave a clear improvement. The ratio is stable; the absolute numbers are not.

On the local Kubernetes cluster with 3 API pods (100 users, 1 minute) the median of three runs through the Docker Desktop port forward was about 4,170 requests/s with a P95 of about 43 ms. One run from inside the cluster reached about 8,877 requests/s with a P95 of about 22 ms. At a fixed 4,200 requests per second the thresholds fail with both 1 and 3 replicas.

### Results

In these tests, the configuration with Redis caching achieved a lower P95 response time and higher throughput than the configuration without caching.

The results indicate that caching can improve performance when catalogue data is requested repeatedly.

However, performance measurements depend on the test environment and workload. Further testing is needed to determine how these results translate to other environments.

## Limitations

The application, PostgreSQL, Redis, and k6 were running on the same machine during the local performance tests. All components shared the available CPU and memory resources.

This affects the results and means the measured performance should not be treated as a guarantee of production performance.

Other known limitations:

- The data is generated and the traffic is artificial. Real users request popular films more often, so the real hit rate may differ.
- The difference between the two measurement series is not explained.
- A scripted Redis outage test under heavy load and a cache stampede test do not exist yet; `performance.yml` still refers to `k6/stress.js` and `k6/outage.js`, which are not in the repository. Use `k6/fixed.js` or `k6/arrival.js` for stress tests.
- The new-film-visible-within-5-seconds requirement is not built: the API has no write endpoint and no cache invalidation.

For a more reliable comparison, both configurations should be tested under the same conditions, with repeated runs and consistent workloads. Testing on dedicated infrastructure would also help show how the application performs when resources are less constrained.

## Conclusion

This project compares the performance of a catalogue API with and without Redis caching.

The results show improvements in response time and throughput when caching is enabled. The automated tests, the security scans and the performance scenarios provide a way to check these results and evaluate the behaviour of the application under different conditions.

The final assessment should consider not only performance improvements, but also the extra complexity and maintenance required to run Redis, and the security measures that a real deployment would need.
