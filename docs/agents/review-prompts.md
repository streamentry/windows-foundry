# In-app review requests

> Load on demand: before adding, changing or testing a Store review prompt or any rating or feedback request. Part of the agent contract; the core rules in [AGENTS.md](../../AGENTS.md) always apply.

## Required review feature for returning users

Every eligible store build must implement a native review request at a natural pause after repeat use. Define a meaningful completion event per product. Default to three completed tasks or rounds across at least three distinct local days. Count every completed round regardless of outcome. Wait until work is saved and the user is idle. Use one shared budget across a suite, never one per mode.

- Persist only local day counts, completion count, last attempt date and version. Reserve the attempt atomically before invoking the API. Allow at most one attempt per version and one per 120 days across updates, whichever is stricter. Respect platform suppression. Never retry on dismissal, failure or an invisible prompt. A new attempt requires a later qualifying session after both limits expire.
- Never interrupt launch, onboarding, active tasks, purchases, sensitive workflows, errors or permission dialogs. Never use notifications, custom rating dialogs, satisfaction screening, rewards, positive-only selection or requests for a specific score. Keep support available to everyone. Suppress requests in child-directed contexts and where channel rules prohibit them. Record channel exceptions and use optional user-initiated feedback for unsupported builds.
- Document the trigger, platform integration and suppression cases. Verify fresh install, eligible return, loss or win, duplicate events, restart, update, offline operation and unavailable API. A request is neither a guaranteed display nor a submitted review. Use aggregate store reports for ratings and written reviews per 1,000 first downloads over comparable periods. Monitor return rates and complaints. Disable intrusive triggers if experience deteriorates.

Use [StoreContext.RequestRateAndReviewAppAsync](https://learn.microsoft.com/en-us/uwp/api/windows.services.store.storecontext.requestrateandreviewappasync) for supported Microsoft Store builds with the owning window initialized. File Organizer should make the before-and-after file paths and undo action visible. Ask after the user closes the reconciliation report, never during moves or recovery.
