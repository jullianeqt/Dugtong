# Contributing to DUG+ONG

Read [`/AGENTS.md`](../AGENTS.md) first. It applies to people as well as AI agents.

## Branches

- `main`: always builds and runs. No direct pushes.
- Feature branches: `feature/<milestone>-<short-name>`, e.g. `feature/06-compatibility-service`
- Fixes: `fix/<short-name>`
- Docs: `docs/<short-name>`

## Commits

Small and descriptive, in imperative mood:

```
feat(matching): add BloodCompatibilityService with lookup table
test(matching): cover all 64 donor/recipient pairs
fix(requests): hide expired requests from donor list
docs: add database design
chore(db): add InitialBloodDonationSchema migration
```

Prefixes: `feat`, `fix`, `test`, `docs`, `refactor`, `chore`, `style`.

## Pull requests

1. Link the issue and milestone (`Closes #12`).
2. Describe what changed and how to test it.
3. Checklist:
   - [ ] Builds, and `dotnet test` passes
   - [ ] Business logic is in Services, not Controllers/Views
   - [ ] Forms use ViewModels, not entities
   - [ ] `[Authorize]` and ownership checks on new actions
   - [ ] `[ValidateAntiForgeryToken]` on new POSTs
   - [ ] Migrations included with their snapshot (if the model changed)
   - [ ] No real personal data in code, seeds, or screenshots (especially IDs)
   - [ ] Nothing from `App_Data/uploads/` committed
   - [ ] Contact, location, and documents only reach authorized users
   - [ ] Docs updated if behavior changed
4. At least one teammate reviews before merging. Use squash merge.

## Code style

- C# conventions: `PascalCase` types/methods/properties, `_camelCase` private fields, `I`-prefixed interfaces.
- One class per file. File name = class name.
- `async` all the way for DB calls (`ToListAsync`, `SaveChangesAsync`). Name methods with `Async`.
- Nullable reference types are enabled. Don't silence warnings with `!` unless you're sure.
- Keep controllers thin: validate, call one service method, return a view or redirect.

## Don'ts

- Don't change the stack or create a new project.
- Don't remove or replace Identity.
- Don't add features outside AGENTS.md (notifications, SMS, chat, directions…) without team agreement. Record new product decisions in `docs/decisions.md`.
- Don't edit migrations that have already been pushed.
