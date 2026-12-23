# Foundry idea registry

See the [250 ranked opportunities](top-250.md), [CSV](top-250.csv) and [research notes](research-250.md). The ranked list includes internal proposals outside the user-submitted registry.

This folder records incoming product hypotheses in a shared format used across App, Mac and Windows Foundry. The registry is an intake and routing tool. A listing does not authorize a build, establish demand, or forecast revenue.

- [registry.json](registry.json) contains this Foundry's routed ideas.
- [schema.json](schema.json) defines the required record fields and allowed states.

## Evidence rules

Treat all ideas and price points as unvalidated until supported by direct user evidence. Quantified market claims in the submitted brief arrived without sources. They are marked unverified in the registry note and are excluded from rankings, sales forecasts and public claims.

Keep idea IDs tied to the source list. Use `related_work` to link existing products and opportunities. Set the disposition to `existing-work-extension` or `overlap-review` when a concept may duplicate current work. Keep user research, paid commitments and measured benchmarks in the Foundry's existing evidence system.

## Promotion

Before building, follow the Foundry's current competitive, security and commercial gates. Offline value needs to solve a real privacy, connectivity, latency or ownership problem. State the specific local workflow and test it on the shipping platform. A cloud feature may remain optional, but it must not silently upload content or block local work.

## Existing catalogs

Windows Foundry's stable product IDs and competitive specifications remain in [docs/products/COMPETITIVE_STRATEGY.md](../docs/products/COMPETITIVE_STRATEGY.md) and `docs/products/competitive-specs.json`.
