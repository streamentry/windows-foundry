# Microsoft Store developer account setup

Account status: the owner has a Company developer account and reported on 2026-12-23 that it already exists. The [tracker](STORE_RELEASE_TRACKER.md) records that it can submit apps, that its vetting status read Pending on 2026-12-23, and that the first 17 submissions are in certification. Business verification and agreement acceptance are not confirmed in this repo; the owner should confirm them in Partner Center. Earlier status, checked 2026-12-18: the owner had selected a **Company** developer account and had not enrolled yet. A person must complete account creation, business verification and agreement acceptance; an agent cannot do those steps for the owner.

Apps and games overview: https://partner.microsoft.com/en-US/dashboard/apps-and-games/overview. Checked 2026-12-23 in the built-in browser, read only, on the owner's account. It lists all 17 first submissions, Invoice Inbox included, each as "Waiting to be released". The page does not show vetting status.

## Before starting

- Use the legal business name and address exactly as they appear in official records. The Store publisher name customers see should be chosen deliberately.
- Have either the business's nine-digit D-U-N-S number (recommended for faster automated lookup) or current official business registration documents ready.
- Use a work email on the business's domain. If the email domain differs, Microsoft may request proof that the company owns the domain.
- If signing in with a Microsoft Entra work account, note that onboarding covers the tenant; the person who completes onboarding gets the default Owner role. Other users need a Partner Center role assigned by an Owner or Manager.

## Enrollment

1. Start at [storedeveloper.microsoft.com](https://storedeveloper.microsoft.com), the supported entry point for the current onboarding flow.
2. Choose **Get started**, then **Company account**.
3. Sign in with the Microsoft account or Microsoft Entra work account that should own Partner Center access.
4. Enter the legal business details and verify them with D-U-N-S or official documents. Enter the company contact and Store support contact details.
5. Complete Microsoft's due diligence, business and employment verification steps, then review and accept the developer agreement.
6. Finish account setup and open the **Apps & Games** area in Partner Center. Allow for manual verification if requested; the verification summary shows any outstanding action.

The current onboarding flow has no registration fee. Microsoft does not support converting an Individual account to a Company account, so the Company selection made for this project is the right one to keep.

## After verification

1. Reserve an app name in Partner Center under **Apps & Games → New product → MSIX or PWA app**.
2. Reserve names when an app is close enough to submit; unused name reservations are removed after three months.
3. Copy the app's exact **Identity name**, **Publisher**, **Publisher display name** and **Store product ID** from Partner Center into `apps/<slug>/store/identity.json`. These are product metadata, not account credentials; never infer or invent them.
4. Keep passwords, identity documents, API credentials and recovery codes out of the repository and chat.

The first product candidate in the repo is `file-organizer` (Invoice Inbox), but its product and data-safety acceptance gates are still open. Do not reserve its name or create a Store identity file until it is ready for a near-term submission.

References: [open a developer account](https://learn.microsoft.com/en-us/windows/apps/publish/partner-center/open-a-developer-account?pivots=store-installer-msix), [prepare your developer account](https://learn.microsoft.com/en-us/windows/apps/publish/prepare-developer-account), [reserve an app name](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/add-on/reserve-your-apps-name), [view app identity details](https://learn.microsoft.com/en-us/windows/apps/publish/view-app-identity-details).
