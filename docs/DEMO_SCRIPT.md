# 5–10 minute demo script

1. **Intro (30 s)** – problem: Excel/email/Teams → duplicates, no capacity control, no security, no reports.
2. **Repo tour (60 s)** – folder layout, layers, README, branches/PRs, Actions tab (green run).
3. **Participant (2 min)** – register → sign in → browse/filter → book a seat → show confirmation notification → *My bookings*.
4. **Capacity & waitlist (2 min)** – use the 2-seat webinar: book with 2 accounts, 3rd user lands on the waitlist → cancel one booking → waitlisted user is promoted + notified. Try booking twice (blocked).
5. **Organiser (2 min)** – sign in as organiser → create event (draft) → publish → *Participants* → mark attendance → download CSV → *Dashboard*.
6. **Super Admin (1 min)** – *Users*: create an Organiser, change a role, deactivate a user. Show an Organiser/Participant is denied admin pages (and `403` in Swagger).
7. **Security (30 s)** – Swagger: call a protected endpoint without a token → 401.
8. **CI/CD & Azure (1.5 min)** – push a small change → Actions builds, tests and deploys → open the live URL and `/health`; show App Settings (secrets hidden).
9. **Wrap-up (15 s)** – architecture decisions and what you'd do next.
