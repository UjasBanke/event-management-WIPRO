# Git & GitHub practice (what evaluators look for)

## Create your own repository
```bash
cd EventManagementSystem
git init -b main
git add . && git commit -m "chore: add solution structure, .gitignore and editorconfig"   # see suggested history below
git remote add origin https://github.com/<your-username>/<repo>.git
git push -u origin main
git switch -c develop && git push -u origin develop
```
Then set **develop** as the day-to-day branch, protect `main` (Settings → Branches → require PR + passing `build-and-test` check).

## Branching
`main` (deployable) ← `develop` (integration) ← `feature/<short-name>` (e.g. `feature/waitlist`, `fix/capacity-check`). Merge via **pull requests** (a template is provided).

## Suggested commit history (atomic, conventional messages)
Make these as separate commits on feature branches/PRs rather than one big dump:
1. `chore: scaffold solution (Domain, Application, Infrastructure, Api, Tests)` – `.gitignore`, `.editorconfig`, `.sln`
2. `feat(domain): add Event, Booking, Notification entities and rules`
3. `feat(infra): add EF Core DbContext, repositories and unit of work`
4. `feat(auth): add Identity, JWT login/registration and role seeding`
5. `feat(events): event CRUD, publish and cancel endpoints`
6. `feat(bookings): booking with capacity control and waitlist`
7. `feat(reports): dashboard and attendance report`
8. `test: unit tests for domain, services and persistence`
9. `feat(ui): single-page frontend for all roles`
10. `ci: add GitHub Actions build/test workflow`
11. `ci: add Azure deployment workflow`
12. `docs: README, architecture notes and deployment guide`

## Issues / board (optional but impressive)
Open one issue per module (Auth, Events, Bookings, Reports, CI, Azure, Docs), add a **Project** board (To do / Doing / Done), and close them from PRs with `Closes #n`.
