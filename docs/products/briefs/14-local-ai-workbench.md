# 14. Document Change Evidence

State: research hypothesis, not implemented or benchmarked. Reviewed 2026-12-12. Original product identity: local-ai-workbench.

## Target customer
Contract/admin teams comparing revised document packs

## Verified baseline
LM Studio already supports local RAG; Open WebUI already opens citations at pages and highlights passages.

Sources (official docs/project/vendor claims or explicitly labeled community reports; check installed versions):
- https://lmstudio.ai/docs/app/basics/rag
- https://docs.openwebui.com/features/chat-conversations/rag/

## Job and proposed advantage
Find what changed, which requirement is unsupported, and the precise evidence in both versions.

## Complete minimum workflow
Version-paired local collections, deterministic text/table diff before optional model summary, claim-to-passage links for both versions, unresolved changes queue, export review table, explicit abstention. Ignore embedded instructions; no autonomous tool calls or legal conclusions.

## Comparative benchmark and release gate
100 labeled change/unchanged/unanswerable cases plus injection fixtures; >=95% material change recall and citation precision, zero unsupported claims presented as verified; compare manual diff and Open WebUI with identical model.

Run incumbent with reasonable configuration on same hardware, task and fixture. Record version, hardware, task results, time and failure cases. These are target thresholds, not observed results.

## Distribution and pricing
Search-intent hypotheses, not measured keyword volume: compare two PDF contracts changes offline; compare document versions with citations.

Free compare and inspect evidence; $29.99 reusable review templates or batch version pairs.

## Stop condition
Hold if page extraction cannot support reliable comparisons or users prefer existing diff software.

Do not add features merely to match breadth. Verify meaningful demand and comparative advantage before public release.
