# Development log

A running record of what I did, what went wrong and what I learned. Newest entries at the bottom.

---

## 2026-11-02: Project kickoff

**Done**

- Settled on the idea: a story-first vanlife app, sitting between Park4night (utility) and Instagram (inspiration).
- Chose the stack: React Native (Expo), ASP.NET Core, EF Core and PostgreSQL.
- Checked the name "Lantern": Companies House shows a "same as" match (only relevant if registering a company), and the only notable app store result was Lantern VPN. UK IPO search still to do.
- Wrote the first draft of the project brief.
- Created the GitHub repo and pushed the initial commit.

**Problems and fixes**

- First push failed. My local branch was `master` and there were no commits, because Git doesn't track empty folders. Fixed by renaming the branch to `main`, adding placeholder files and committing before pushing.

**Learned**

- Git ignores empty folders, so `.gitkeep` files are needed.
- Companies House name checks and trademarks are separate things.

---

## 2026-11-03: Planning documents

**Done**

- Moved the brief into `docs/brief.md` and wrote a README that links to it.
- Wrote ADRs 001 to 005: region-only location, working name, tech stack, EXIF stripping, cursor pagination.
- Created GitHub labels, a Project board and 14 user stories as issues (11 MVP, 3 Phase 2).

**Decisions**

- No exact coordinates are collected, ever. Location is a user-chosen region (ADR 001).
- Likes, follows and search moved to Phase 2 to keep the MVP small.

**Learned**

- Acceptance criteria make each story testable, and each issue can later be closed by a pull request using `Closes #n`.

---

## 2026-11-04: Wireframes and region picker

**Done**

- Wireframed the core screens in Figma (feed, stay details, create stay, region picker) and added them to `docs/wireframes/`.
- Worked through the region picker design and wrote ADR 006.

**Problems and fixes**

- Figma wouldn't export my designs because they were loose on a page. Wrapping each screen in a frame fixed it.

**Decisions**

- Region picker is a searchable, hierarchical list rather than a map pin, so the interface itself discourages dropping a pin on the exact spot (ADR 006).

**Next**

- Scaffold the API solution and add CI, then scaffold the Expo app.
- Write the design tokens.
- Start Week 2: auth, region seeding and create-stay.

---

## 2026-11-04: API scaffold and CI

**Done**

- Scaffolded the API solution on .NET 10 with five projects: Domain, Application, Infrastructure, Api and UnitTests. References point inwards (Api → Application → Domain), so business logic doesn't depend on the database or web framework.
- Pinned the SDK with `global.json` and reduced `Program.cs` to a minimal app with OpenAPI and a `/health` endpoint.
- Added a root `.gitignore` covering .NET, Node/Expo and secrets.
- Wrote the first GitHub Actions workflow (`api-ci.yml`): on every push to `main` and every PR touching `api/`, it restores, builds and tests on a clean Ubuntu machine.
- Opened a PR for the scaffold. CI result: [green / failed, and what I fixed].

**Decisions**

- Moved to .NET 10 because .NET 8 support ends this month (ADR 007).
- Used a layered architecture so logic is testable without a database (ADR 003).

**Problems and fixes**

- **242 files staged.** I nearly committed build output because the repo had no root `.gitignore`. `git status` only showed `src/` and `tests/` as collapsed folders, so I only found `bin/` and `obj/` by running `git status -uall`. Fixed by adding a `.gitignore` before committing.
- **`master` vs `main`.** My default branch was `master`, but the workflow's push trigger was `main`, so CI wouldn't have run after merging. The PR trigger would still have worked, which made the problem easy to miss. Fixed by renaming the branch to `main` [or: by changing the trigger].
- **PowerShell vs bash.** Wildcards like `src/*/*.csproj` don't expand in every shell, so I listed projects explicitly.

**Learned**

- CI starts from an empty machine each run, so it catches things that only worked locally.
- The `paths` filter saves runs on unrelated changes, but would block merging if I made the check required and then opened a docs-only PR, because the workflow wouldn't run.
- `--no-restore` and `--no-build` stop later steps repeating earlier work.
- `.gitignore` should exist before the first scaffold, and checking `git status -uall` or `git diff --cached --stat` before committing is worth the few seconds.
- A PR description should say what changed, why and how to test it, not list files.

**Next**

- Scaffold the Expo app and add `mobile-ci.yml`.
- Write the design tokens.
- Start Week 2: ASP.NET Core Identity and JWT auth, then region seeding and create-stay.

---

## 2026-11-17: Seeder integration tests and the region read path

**Done**

- Added Testcontainers integration tests for `RegionSeeder`: a shared
  Postgres fixture applying the real migrations, and tests for insert,
  idempotency, update-on-difference, input order, never-delete and parent
  links.
- `SeedAsync` now returns `RegionSeedResult(Inserted, Updated)` so tests
  assert on counts, not log text.
- Started the read path: `RegionDto` (positional record, `RegionType`
  enum) and `IRegionRepository` with one method, `GetAllAsync`, ordered by
  `Id`.
- Configured `JsonStringEnumConverter` in Api (not yet verified: no
  endpoint).

**Decisions**

- Enum on the DTO, not a string, so the generated TypeScript client gets a
  union of valid values. Cost: the Domain enum is now part of the public
  contract.
- Serializer settings live in Api, not on the Domain enum.
- Repository returns DTOs (reads) and will project in the query. No
  service until there is real logic to put in it.
- Only `GetAllAsync` for now. `GetById` and child lookups wait for a real
  caller.

**Learned**

- Breaking the code on purpose is what proves a test.
- Forcing every row to `Modified` made the idempotency test and the
  changed-value test fail (`Updated = 5`). The exact count caught
  something an end-state assertion would have missed.
- Records, structs and classes differ in copying and equality, and
  `public` versus `internal` decides who may depend on a type.
- Enums serialise as numbers by default, so a string enum has to be
  configured, and that belongs in Api.

**Next**

- `RegionRepository` in Infrastructure (order, project, `AsNoTracking`),
  with a test proving the order.
- Collection fixture so test classes share one container.
- `GET /regions`, then `curl` and `/openapi/v1.json` to check the enum
  appears as names.
- ADRs: enum on the wire, and the ADR 008 edits (sort reasoning, tests now
  exist).
- Proximity test.

## 2026-11-19: First endpoint: GET /regions

**What I did**
- Chose minimal APIs over controllers and wrote ADR 010, including the costs I'm accepting (less built-in structure, I have to keep it tidy myself).
- Built `GET /regions` as a `RegionEndpoints` class with `MapGroup("/regions")` and a handler taking `IRegionRepository` and a `CancellationToken`.
- Checked it with `curl` and the OpenAPI document, then added a test for how far a locality can be from its parent region.

**What went wrong, and what I learned**
- **Route and handler disagreed.** I copied the `/{id:int}` example, so `GET /regions` returned 404 while `GET /regions/3` would have returned every region. The route, handler name, parameters and body all have to describe the same operation. I also now understand that `MapGroup` adds its prefix to each endpoint's path.
- **A 404 on correct-looking code.** Before suspecting the code again: is the running process the new build, and is `MapRegionEndpoints()` actually called? [fill in which it was]
- **`IResult` hides the response type.** The OpenAPI document showed `200 OK` with no content. Switching to `TypedResults.Ok` made the schema appear. `Ok<T>` is the type, `TypedResults` is the factory.
- **My seed tests missed a real data bug.** The curl output showed Hawes under the Peak District instead of the Yorkshire Dales. My tests checked that a parent *exists*, not that it's the *right* one. The new proximity test (haversine, 50 km) failed with "Hawes is 111.16 km away from Peak District", and passed once I fixed the data. The threshold sits between the valid pairs (about 15 km) and the error.
- **`Assert.Fail` and the compiler.** Removing a `return;` after it broke the build: the method throws, but the compiler doesn't know it never returns. Also, `Assert.NotEmpty` inside an `Assert.All` lambda guards nothing, because an empty list never runs the lambda.

**Also from 18 Nov (not logged then)**
- One Postgres container is shared by all test classes with a collection fixture. `ResetAsync` is what keeps tests independent: without it, leftover rows make failures depend on test order.
- Added an `.editorconfig` and ran the formatter as its own commit first, so the feature commits stayed readable. The formatter stripped the byte order mark from the generated EF migration, so `charset = utf-8-bom` for migrations stops that.

**Decisions**
- Minimal APIs in `Lantern.Api/Endpoints/` (ADR 010).
- 18 tests passing, PR merged.

## 2026-11-23: Strict numbers and HTTP-level tests

**What I did**
- Set `JsonNumberHandling.Strict`: the OpenAPI document had typed `id` and the coordinates as number-or-string, and afterwards `id` was a plain `integer`.
- Added `Microsoft.AspNetCore.Mvc.Testing`, a `LanternApiFactory`, and four tests in `Api/RegionEndpointsTests.cs` that parse the raw JSON.
- Wrote ADR 011 (enums as names, strict numbers).

**What went wrong, and what I learned**
- **"Hosting failed to start" after seeding.** The seeder log was fine; a stale terminal was still running the old API on port 5073. `lsof -i :5073` found it.
- **`dotnet add package` took the latest version** (11.0.0) for a net10.0 project and failed with `NU1202`. I now pin a version that matches the target framework, and replace a floating `10.0.*` with the exact one.
- **The factory runs the app as `Testing`, not `Development`.** That way user secrets never load and the dev seeding doesn't run. If the connection string key is wrong, the app fails to start instead of quietly using another database. I use `UseSetting` for the connection string.
- **Parsing raw JSON in the tests** (`JsonDocument`, `ValueKind`) rather than deserialising into `RegionDto`, which would accept either enum shape and hide the thing I'm testing.
- **I proved each test can fail:** removing `JsonStringEnumConverter` broke the enum test, and `WhenWritingNull` broke the null-parent test (a missing property, not a wrong value).
- **A claim I got wrong.** I expected the contract test to guard `NumberHandling.Strict`, but `GET /regions` doesn't read a body and OpenAPI isn't mapped in `Testing`. The line is currently unguarded. A passing suite only tells me about what's actually tested.

**Decisions**
- Enums as names, strict numbers, configured in the Api layer (ADR 011).
- 22 tests passing.

**Still open**
- A test for strict numbers, once an endpoint takes a request body.
- Seed README and licence for the region data; ADR 008 edits; tests for the seeder's missing-parent and parent-loop errors; the placeholder unit test.

## 29 Nov 2026: Mobile scaffold

**Goal**
Build the foundations for the mobile app, get it running on my iPhone through Expo Go,
and set up CI with a passing result.

**What I did**
- Created the Expo app with the blank TypeScript template, in strict mode.
- Set up React Navigation with a first Regions screen.
- Ran the app on my iPhone through Expo Go.
- Set up checks: strict TypeScript, ESLint, Prettier and `.editorconfig`.
- Added a GitHub Actions workflow (`mobile-ci.yml`) that runs typecheck, lint and format
  check. It passes, and PR #1 is open.
- Deleted the template's `LICENSE` and `AGENTS.md`, as they weren't mine. I'll choose a
  licence for Lantern later.

**What went wrong / what I learned**
- Expo Go said "No usable data found" when I scanned the QR code. The app had been
  offloaded from my phone to save memory. I reinstalled it and it worked.
- `expo lint` passes with warnings by default, so they would pile up unread. I added
  `--max-warnings 0` so any warning fails the check.
- `expo lint` said "No files matching src" because the folder was empty. It only lints
  certain folders by default (src, app, components), so it was fine once I added files.
- A `packageManager: yarn` line appeared in `package.json` and I don't know why. I removed
  it and I'm watching to see if it comes back after installs.
- My first CI draft called `build` and `test` scripts that don't exist and used Node
  18.0.0. I fixed the scripts and moved to Node 22, because Expo SDK 58 needs 22.13 or
  higher.

**Decisions**
- [ADR 012](docs/decisions/012-mobile-stack-and-structure.md): Expo blank TypeScript,
  React Navigation, feature folders, plain `fetch` with generated types. The one I most
  want to remember is generating types from the API's OpenAPI document, so the app and API
  can't silently disagree.

**Next**
- Generate the typed API client from `/openapi/v1.json`.
- Build the Regions screen on top of it.

## 3 Dec 2026: Mobile testing with Jest

**Goal**
Add tests to the mobile app, starting with `buildRegionRows`, and get them running in CI.

**What I did**
- Installed Jest with the `jest-expo` preset using `npx expo install`, and added a `test`
  script.
- Wrote five tests for `buildRegionRows`: a normal tree, an empty list, a missing parent,
  a parent loop and sibling sort order.
- Added an `npm test` step to `mobile-ci.yml`.
- Wrote ADR 013 for the decision.
- Ran `npm audit` and updated `cross-spawn` (see below).

**What went wrong / what I learned**
- TypeScript said `describe` wasn't found even though `@types/jest` was installed.
  TypeScript 6 no longer loads every `@types/*` package automatically, so I had to add
  `"types": ["jest"]` to `tsconfig.json`.
- My loop test called `buildRegionRows` once outside `expect(() => ...)`, so the error
  escaped and failed the test instead of being checked. Only the call inside the arrow
  function should exist. I made the same mistake in the seeder test.
- My first sort test couldn't have failed. The siblings were already in alphabetical order
  in the input, so deleting the `sort` line would still pass. It also had the wrong
  expected order, because parents come before children. I fixed it by putting the siblings
  in the wrong order on purpose.
- `npm audit` showed one critical in `cross-spawn`. It's a Windows-only command injection
  in a build tool, not part of the app, and I'm on a Mac. A safe fix existed, so I ran
  `npm update cross-spawn` and the lockfile diff was three lines.
- `npm audit fix` would have changed about 100 packages, and `--force` would have
  installed Expo 52, which is a downgrade from SDK 58. I didn't do either. Three moderate
  issues remain in `minimatch` through Expo's own dependencies. I'll check again after
  the next Expo patch.

**Decisions**
- [ADR 013](docs/decisions/013-mobile-testing-with-jest.md): Jest with `jest-expo`, tests
  next to the code, and screens left for React Native Testing Library later.

**Next**
- Clean up the API tests, then decide where the regions data comes from.

---

## 3 Dec 2026: API test cleanup

**Goal**
Close the small open test items from the regions work.

**What I did**
- Removed the empty `Lantern.UnitTests` project, and its entry in `Lantern.slnx`.
- Added a test that region ids are unique.
- Renamed `RegionSeedTests` to `RegionSeedDataTests` with `git mv`, so it's clear it tests
  the data and `RegionSeederTests` tests the seeder.
- Added a test that `NumberHandling` is `Strict`.
- Updated ADR 011 now that the strict numbers setting is covered.

**What went wrong / what I learned**
- After I deleted the unit test project, the solution file still pointed at it, so the
  build would have broken. I found the line with grep and removed it with `dotnet sln`.
- My grep failed with `no matches found`. I was in `mobile/`, not the repo root, and zsh
  expanded the unquoted `*` before grep saw it. Quoting `'*.slnx'` fixed it.
- The unique-id test failed correctly when I duplicated an id, with `Collection: [3]`
  naming the clash. Asserting on the list of duplicates is better than comparing counts.
- The strict numbers test checks the configured setting, not behaviour. `GET /regions`
  doesn't read a body, and `/openapi/v1.json` is only mapped in Development, so I didn't
  want to change production code for a test. It failed with `Expected: Strict`,
  `Actual: AllowReadingFromString` when I broke `Program.cs` on purpose. A behaviour test
  belongs with the first endpoint that accepts JSON.

**Decisions**
- No unit test project for now. I'll add one back when the first real domain logic
  arrives.

**Next**
- Decide where the regions data comes from (ADR), then design places and stories.

## 7 Dec 2026: Region definitions

**Goal**
Work out what Country, Area and Locality actually mean for the UK, and how many regions
that gives me, before building any real region data.

**What I did**
- Decided to stick to England, Scotland and Wales for the MVP. Northern Ireland is left
  for later because OS Open Names only covers Great Britain.
- Downloaded OS Open Names as a GeoPackage and explored it with `sqlite3`.
- Wrote [ADR 014](docs/decisions/ADR014.md).

**What went wrong / what I learned**
- My first ideas didn't work. Counties and council areas vary hugely in size, and a
  population threshold of 2,000 would drop Hawes. Scotland's official settlements start at
  500, so 2,000 isn't a standard anywhere.
- I opened the wrong path in `sqlite3`, so it quietly created an empty database and
  `.tables` showed nothing. I found the real file with `find` and deleted the 0-byte one.
- Carlisle is classified as a City, not a Town, so "Town or Village" would have dropped
  every city. Locality is City, Town or Village: 16,581 places.
- Hawes is a Village in the data, so no population rule was needed at all.
- The data uses the current official county names, so Carlisle is in "Cumberland" and
  Windermere is in "Westmorland and Furness". I'm accepting them.
- 784 English places had no county value. They were all in metropolitan districts, so the
  fallback is the county or unitary authority, or the district when there isn't one.
- 961 place names are shared by more than one place, and 117 still clash within the same
  county. Search results will need a tie-breaker.
- OS has nearly 3,000 islands, including rocks, and Arran and Great Cumbrae are `landform`
  rows and not places. So islands will be a curated list.

**Decisions**
- [ADR 014]: Areas are designated landscapes, islands with several towns (curated) and
  counties or council areas. Localities are the cities, towns and villages. A stay is
  placed at an Area or a Locality, never a Country, so the user can choose to be vaguer.
  Places show as `Name, Area, Country`. Where an island and a designation overlap, the
  island wins (Isle of Arran). A border Area takes the country of its centroid.
- Regions are only ever searched, so there'll be no "list everything" screen.

**Next**
- Check the licences on the designated landscape boundary data.
- Write the search ADR and the importer ADR, which replaces the hand-written seed file.
- Build the curated island list.
- Later: change `GET /regions` into a search, and retire the hierarchy screen.

## 8 Dec 2026: Region search design

**What I did**
- Designed how region search works and wrote it up as ADR 015: `GET /regions?q=`
  with a 3-character minimum, results limited to Areas and Localities, and the app
  building the breadcrumb from structured parts.
- Decided the ranking: exact match first, then prefix, then contains. Ties go to
  the more popular kind of place (designated Areas and islands, then Cities, Towns,
  Villages, then administrative Areas), then alphabetical.

**What I learned**
- The OS spec said `postcode_district` is only filled in for roads. I checked the
  real data and it is filled in for all 16,581 Localities. The spec was wrong, or
  at least out of date, so I will check it again on every release.
- Using it to tell places apart cut the name + county clashes from 117 to 8. The
  8 left share a postcode district too, so I accepted them.
- Ranking is just the order results come back in. A vanlifer typing "new" expects
  the well-known places first and will type more for a small village.

**What went wrong**
- I guessed `postcode_district` would be empty for places because the spec said
  so. Running a query showed otherwise. I should check the data before designing
  around a spec.

**Decisions**
- ADR 015: region search.

**Still open**
- Where the Scottish National Parks boundaries come from, and their licence. The
  ONS listing didn't show one.
- The attribution wording for the Welsh National Parks.
- The curated island list and the exclusion list.
- The importer, which replaces the hand-written seed from ADR 008.
- Turning `GET /regions` into search, which changes its tests and generated types
  and makes the hierarchy screen obsolete.

**Next**
Importer design, since search needs the real data loaded to be worth building.

## 8 Dec 2026 (evening): Region importer design

**What I did**
- Designed how the region data gets into the database and wrote it up as ADR 016.
- Decided it's a separate console project, `Lantern.Importer`, that references Domain
  and Infrastructure and never touches the API.
- Decided it reads the OS GeoPackage with `Microsoft.Data.Sqlite` and decodes the
  geometry with NetTopologySuite.
- Decided one run is one transaction, so a failed run leaves the database as it was.
- Decided re-runs update by a stable key and retire places that disappear, instead of
  deleting them.
- Decided the importer checks itself before it commits: hard rules that must always
  hold, plus limits on how much the data can change between releases.

**What I learned**
- A GeoPackage is just a SQLite file, so I can read it with ordinary SQL. Only the
  geometry column needs special handling.
- Checking where `DbContext` and `Region` live (Infrastructure and Domain) before
  choosing a design meant I didn't need a refactor. The importer can reference those
  two projects directly.
- The numbers I worked out earlier (16,581 Localities and so on) are right for this
  release only. Next quarter's will differ, so the checks use rules and a tolerance
  instead of exact counts.
- Deleting a region would break any stay that points at it. Retiring it keeps old
  stays working, and stops new stays and search from using it.

**Decisions**
- ADR 016: region importer.

**Assumptions to check**
- OS `id` is stable across releases. I only have one release, so I can't prove it yet.
  I'll check it when the next one comes out.
- The 5% drift limits are guesses until I see how much a real release changes.

**Still open**
- How the geometry work is done (which Locality sits in which designated landscape or
  island, and an Area's country from its centroid).
- Whether the English designation boundaries are in British National Grid like the
  Scottish and Welsh ones.
- The curated island list and the exclusion list.
- Where the Scottish National Parks boundaries come from, and the Welsh attribution
  wording.
- Areas need their own stable keys, because they don't have OS ids.

**Next**
Settle the geometry question, then start building the importer. Search needs real
data before it's worth building.

## 11 Dec 2026: Geometry rules for the importer

### What I did
- Downloaded the England National Parks and National Landscapes boundary files from
  Natural England and checked them: the CRS, how many features, and which columns they
  have.
- Settled the geometry rules for the importer and added them to ADR 016.
- Added a note to ADR 014 saying the centroid rule for an Area's country is now only a
  fallback.

### What I found
- Both files are in British National Grid (EPSG:27700), the same as the OS data. That
  means containment checks can run straight away in England, with no projection library.
- 10 National Parks and 34 National Landscapes.
- The `CODE` column is a number in one file and text in the other, and the two ranges
  overlap. A National Park and a National Landscape can both be `5`, so an Area's key has
  to include the kind, like `national-park:5`.
- The names are inconsistent. The National Parks are all upper case and the National
  Landscapes use things like `Isle Of Wight`. So display names will be a small curated
  list, and the importer fails if a designation has no entry.
- Isle of Wight and Isles of Scilly are National Landscapes but also islands, so they
  hit the rule that an island beats an overlapping designation.

### What I learned
- A GeoPackage records its CRS inside the file (`gpkg_geometry_columns`), so one query
  answers it. I'd have been guessing from the metadata page otherwise. GeoJSON would not
  have shown it.
- My centroid rule from ADR 014 turned out to be mostly unnecessary. Each designation
  file already covers one country, so the country is known from where the file came from.
  I narrowed the rule to a fallback.
- A landscape that crosses a border, like Wye Valley, ends up as one Area per country.
  The breadcrumb tells them apart and each Locality gets the right one.

### Decisions
- ADR 016 updated: a Locality's parent is decided by point-in-polygon on its OS point,
  checked in the order island, designated landscape (same country only), administrative
  Area. A place matching two designations fails the import.
- ADR 014 updated: centroid rule is now a fallback.

### Still open
- Check the Scottish and Welsh boundary files are really in 27700, and whether Scottish
  National Scenic Areas overlap National Parks.
- The curated island list, the exclusion list and the display-name list.
- Whether Isle of Wight and Isles of Scilly replace their National Landscapes.
- The Scottish National Parks source and licence, and the Welsh attribution wording.

### Next
Download the Scottish and Welsh files and run the same CRS check, then start the
importer: open the GeoPackage and print the Locality count.

## 15 Dec 2026: Reading the designation boundaries

### What I did
- Added a reader for the England National Parks and National Landscapes boundary files.
- The importer now takes a second argument, a folder containing the designation files
  with fixed names, and prints how many of each kind it found.
- Added tests for the reader.

### What I found
- The real run reads 10 National Parks and 34 National Landscapes, which are the counts I
  checked by hand on 11 Dec.
- Every boundary in both files is a valid polygon in British National Grid. I'd made the
  importer fail on invalid shapes, but it never had to.
- The `CODE` column is a number in one file and text in the other. Reading it as text and
  putting the kind in the key (`national-park:5`) keeps the two apart.

### What went wrong
- I tried to move the downloaded files with the placeholder `<...>` brackets still in the
  command, so the shell treated them as redirection and `mv` got no source. I'd also
  used the National Parks name for the National Landscapes file, which would have meant
  the importer read the wrong data as parks. It's worth checking file names and sizes
  after moving them.
- I ran the test suite on `main` instead of branching first, and had to move my changes
  onto a branch.

### What I learned
- A GeoPackage lists its own layer in `gpkg_geometry_columns`, so the reader asks the file
  instead of hard-coding the long table names.
- SQL can't take a table name as a parameter. Names from the file go into the query text,
  so I quote them (doubling any `"`), which stops a strange file injecting SQL.
- Making a test fail on purpose proves it's checking something. Removing the validity check
  made the bow-tie test fail with "No exception was thrown", and restoring it fixed it.
- Failing on invalid data is a decision, not a default. If a real file did have a broken
  shape, I'd want to choose how to repair it, not let the importer change it quietly.

### Decisions
- A data folder with fixed file names, not one option per file or a config file.
- The country of each designation comes from `DesignationSources` in code, as ADR 016 says.

### Still open
- Curated display names (`Peak District`, `Isle of Wight`), with the importer failing when
  a designation has none.
- The Scottish and Welsh files, and whether Scottish National Scenic Areas overlap National
  Parks.
- The curated island list.
- Assigning each Locality to an Area by point-in-polygon.
- Writing to Postgres, which needs a migration for the source key and the retired flag.

### Next
The display names, then point-in-polygon.
