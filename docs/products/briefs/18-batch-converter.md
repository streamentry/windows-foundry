# 18. Marketplace Delivery Converter

State: JPEG/PNG delivery slice measured head to head with Caesium CLT 1.5.0 and NConvert 7.315 (XnConvert's engine) through the real UI: 0 wrong deliveries; NConvert matches it on deliverable images but delivers damaged JPEGs and blackens transparency (apps/batch-converter/PRODUCT.md, 2026-12-16). No timed user tasks.

## Target customer
E-commerce sellers and catalog agencies

## Verified baseline
XnConvert supports over 80 actions, many formats, presets and watch folders; Caesium compresses images. Generic conversion is saturated.

Sources (official docs/project/vendor claims or explicitly labeled community reports; check installed versions):
- https://www.xnview.com/en/xnconvert/?pp=iaqb
- https://github.com/Lymphatus/caesium-image-compressor

## Job and proposed advantage
Deliver a verified folder that passes a client or marketplace's exact image requirements, not just convert media.

## Complete minimum workflow
User-defined/versioned contract: dimensions, aspect, max bytes, format, alpha/background, color profile, filename pattern and metadata policy. Search feasible encodings within quality limits; preflight per image; output separate directory and machine-readable compliance manifest; no claim of marketplace acceptance beyond declared rules.

## Comparative benchmark and release gate
200 diverse images, alpha, high entropy, EXIF rotation and impossible constraints; 100% outputs marked pass actually meet contract; >=95% feasible inputs converted; originals byte-identical. Compare XnConvert/Caesium plus verification script for end-to-end time.

Run incumbent with reasonable configuration on same hardware, task and fixture. Record version, hardware, task results, time and failure cases. These are target thresholds, not observed results.

## Distribution and pricing
Search-intent hypotheses, not measured keyword volume: batch images under 500 KB exact size; ecommerce image requirements checker.

Free complete single delivery/export; $19.99 reusable client contracts and multi-batch queues.

## Stop condition
Kill if users only need simple resizing or current preset+script workflow wins.

Do not add features merely to match breadth. Verify meaningful demand and comparative advantage before public release.
