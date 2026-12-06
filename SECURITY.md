# Security Policy

This repository is an individual student project (Fontys, Complex Software Systems): a film catalogue API with PostgreSQL and Redis, run with Docker Compose and Kubernetes. It contains dummy data only and is not used in production.

## Supported versions

Only the latest commit on the `main` branch is supported. Older commits and feature branches do not receive security fixes.

## Reporting a vulnerability

Please do not open a public issue for a security problem.

Report it privately with GitHub's private vulnerability reporting: open the **Security** tab of this repository, choose **Report a vulnerability** and describe:

- what the problem is and where it is (file, endpoint or component),
- the steps to reproduce it,
- the impact you expect.

## What to expect

- I will confirm that I received the report as soon as I can, normally within 7 days.
- I will tell you whether I accept it as a vulnerability and what I plan to do.
- Fixes are made on a branch, reviewed through a pull request and merged after the required checks pass.
- After the fix I will publish a short security advisory, and I will credit you if you want that.

## Automated security checks

Pull requests are checked with dependency vulnerability scanning, secret scanning (gitleaks), container image scanning (Trivy) and CodeQL code scanning. Dependabot proposes updates for NuGet packages, GitHub Actions and Docker base images.

## Scope and known limitations

- Redis has no password. It is only reachable inside the Docker Compose network or the Kubernetes cluster (ClusterIP) or on 127.0.0.1 for local development. This is an accepted risk for this experiment, because it holds dummy data only.
- Do not run this project with real personal data.
