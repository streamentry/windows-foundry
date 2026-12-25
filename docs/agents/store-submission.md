# Publishing an app to the Microsoft Store

The whole path from a finished app to "In certification", as used for the first 17 submissions on 2026-12-23. Listing text rules are in [store-listing](store-listing.md); what agents may decide alone is in [AGENTS.md](../../AGENTS.md#store-declarations-agents-may-decide). The [tracker](../STORE_RELEASE_TRACKER.md) holds every Store ID, submission ID and status.

**Before anything:** submitting needs the owner's authorization for that app. The owner signs in to Partner Center; agents never enter passwords or codes.

## 1. Prepare the app in the repo

1. `app.foundry.json`: status `beta` or `ready`, and `msix` in `packaging`.
2. Art: PNGs in `apps/<slug>/store/assets` at the sizes in `tools/foundry_msix.py`.
3. `apps/<slug>/store/listing.json`: description, short description, features, keywords, category, and `restrictedCapabilities` with one reason (500 characters at most) per restricted capability. Read the code of the project named in `entryProject` before writing a reason. QuietBar's first reason described a Win32 version that does not ship.
4. A real screenshot: add `tests/ui/store-shots.ps1` and run `ui-capture.yml`.
5. Does the app change a setting that Windows or another program reads under `HKCU\Software`? A package keeps such writes private, and writing the real registry needs the restricted capability `unvirtualizedResources`. Microsoft refused it twice for Explorer Doctor (2026-12-24), even limited to one key with a full reason. Do not ask for it again: design the Store version to work without it.
6. Does the app start a second program? Use one exe with a command-line mode. A referenced helper project loses its exe in a Native AOT package (the packager now fails on this).
7. Add a drive in `tests/ui` for the app's main job. Install and launch tests alone passed two broken Explorer Doctor packages.

## 2. Reserve the name

Partner Center, Apps and games, New product, MSIX or PWA app. Reserving a name creates the product. Copy the identity from Product identity into `apps/<slug>/store/identity.json`; never guess it. A taken name keeps the Reserve button grey. To rename later, reserve the new name under Manage app names and choose it as Product name in the listing; the dashboard keeps showing the first name (Port Doctor shows as Port Lens), customers do not see it.

## 3. Build, test and check the packages

Both runs must be of the same commit:

```powershell
gh workflow run msix-package.yml --ref <branch> -f slug=<slug> -f version=1.0.0 -f flavor=test -f drive=apps/<slug>/tests/ui/<drive>.ps1
gh workflow run msix-package.yml --ref <branch> -f slug=<slug> -f version=1.0.0 -f flavor=store
python tools/store_packages.py <slug> --test-run <id> --store-run <id> --out <folder outside the repo>
```

- `drive` takes full repo paths, comma-separated. A bare file name fails after the certification kit, with no FAIL line.
- One run takes about 10 minutes and only a few run at once: 34 runs took about 35 minutes. Start the next app's forms meanwhile.
- `store_packages.py` prints READY only when both runs passed, the smoke test reached uninstall, the certification kit passed, and each package is this app's, intact, complete and under 10 MB.
- 10 MB is the limit of the browser upload tools, not of the Store. Packages are about 4 to 6 MB because they use Microsoft's shared Windows App Runtime.
- The test flavor's ARM64 package is installed, launched, updated and uninstalled in CI on a `windows-11-arm` runner (job `smoke-arm64`; a virtual machine, with no UI drive). The store flavor's ARM64 package is only built, never run. Say so when you report.

## 4. Fill in the submission

Base address: `https://partner.microsoft.com/en-us/dashboard/products/<StoreID>/submissions/<SubmissionID>/`. Overview: `/products/<StoreID>/overview`.

[`tools/partner-center.js`](../../tools/partner-center.js) does the typing and checking. Paste it on the page, then call the step. An agent can load it without pasting: add a file input with page script, upload the file to it, then run `(0,eval)(await input.files[0].text())`. A page load clears it. **Steps throw when a check fails, which also stops a batch of browser actions.** Never batch a later step behind one that only returns false: that is how one app was submitted without Windows desktop ticked and had to be withdrawn and resubmitted.

| Page | What to do |
| --- | --- |
| `availability` | All markets, base price currency USD, price 0, no free trial. Save. By hand. |
| `properties` | `await pc.properties('DeveloperTools', 'Utilities')`, check, Save. The privacy answer is Yes, because usage statistics are sent. |
| `ageratings` | `await pc.ageRatingAllNo()` only if every content answer is truly No. Check the preview, tick the IARC terms box, Save. |
| `managelanguages?producttype=app` | First time: add English (United States). |
| `listings?languageid=4` | Upload the screenshot through the page's image input. `pc.listingInput()`, upload `listing.json` to the new input, `await pc.listing()`. |
| `packages` | Upload both `.msixupload` files to the page's one file input, one after the other. Wait about a minute, **reload**, `pc.savePackages()`. |
| `managelanguages?producttype=app` | Only for a package with more than English: every packaged language got its own Incomplete listing. `await pc.keepOnlyEnglish()`, then Save. The app keeps its languages. |
| `options` | `pc.options({...restrictedCapabilities})`. Publish as soon as it passes certification. |
| `/products/<StoreID>/suppinfo/additionaltestinginfo` | Notes for testers, from `certificationNotes` in `listing.json`. Optional, but fill it in for any restricted capability other than `runFullTrust`: the reason box holds only 500 characters. Save with the disk icon next to the title. |
| `overview` | `pc.submit()`, wait about 15 seconds, `pc.status()` says In certification. Close the survey. |

What the pages do that looks like a fault:

- Save stays grey right after an upload, and "Analyzing package" can stay on screen after the file was accepted. Reload.
- "This package didn't finish processing. Remove it and upload it again." usually clears by itself. Reload once a minute for a few minutes before removing anything.
- While packages are processing, Windows 10/11 Desktop is not ticked yet. Overview can still say Complete.
- Keywords are not kept (seen 2026-12-24): the page shows them but saves an empty list, with typed input too. They are optional. Reload the listing to see what was saved.
- After a refusal the button says "Resubmit for certification" and Pricing shows "Read only", so `pc.submit()` throws. Check the overview by eye: every other section Complete, both packages Validated, then press the button.
- To replace packages in a refused submission, upload the higher version. The old files say they "will be removed after you save this page".
- Uploading a new screenshot to the first image slot replaced the old one (seen 2026-12-25). Look at the page before saving.
- The warning that `runFullTrust` requires approval is expected.
- A page can hang just after Submit. Reload the overview and read the status before pressing anything again.
- Pages need about 10 seconds to load. Work in several tabs so the waits overlap (9 tabs at most in the built-in browser).

## 5. After submitting

1. Open the locked `packages` page again: Windows 10/11 Desktop must be ticked and both files listed. If something is wrong, choose Cancel certification on the overview, correct it and submit again.
2. Record the submission in the [tracker](../STORE_RELEASE_TRACKER.md), commit and push.
3. Certification takes a few hours, up to 3 business days, then the app publishes by itself. The dashboard says "Waiting to be released" until then.
4. If it fails, the dashboard says "Attention needed". Read the certification report (View report opens an address that ends in the report number; read it at `/products/<StoreID>/certification/reports/<id>`, opened directly, because the built-in browser blocks the new tab), fix the cause in the repo, and go back to step 3 with a higher version when the package changed.
5. When the listing is live, open its public page and change its tracker row to the **Live** wording; the site reads that row ([website](website.md)). Update the status line in its PRODUCT.md. Open public pages one at a time: opening about 25 at once got this PC blocked with HTTP 403 for a while.
