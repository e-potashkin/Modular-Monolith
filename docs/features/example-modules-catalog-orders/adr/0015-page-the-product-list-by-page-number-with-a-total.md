---
status: Accepted
owner: "Eugene Potashkin"
reviewers: ["Tech Lead"]
updated_at: "2026-12-22"
feature_size: "L"
ticket: "none — roadmap step 10"
---

# 0015 — Page the product list by page number with a total

- **Status:** Accepted
- **Date:** 2026-12-22
- **Deciders:** Eugene Potashkin (owner). Decided in `spec.md` on 2026-12-22 and recorded here; the `design` walk did not re-open it.

## Context

The Catalog's list is the skeleton's one paginated read. `spec.md` AC-05 fixes its behaviour: a page number and a page size, 20 by default and 100 at most, the total number of products, and an order by name and then by product identifier. `.claude/rules/performance.md` prefers reading by the last item seen for large sets.

## Decision drivers

- AC-05 and AC-05b.
- `spec.md` §6: p95 at most 150 ms for one page of 50 products from 10,000; a page of 101 is refused.
- Quality goal 1 (exemplarity): the simplest paging a calling service understands.

## Considered options

1. **Page number with a total** — skip and take by page number, plus a count of all products.
2. **Read by the last product seen** — the caller sends the name and identifier of the last product it saw; no total. Rejected by the owner in `spec.md` on 2026-12-22; listed because it is the alternative a reader will ask about.

## Decision outcome

**Chosen:** Page number with a total. The spec measures the example at 10,000 products, where skipping rows is cheap, and a calling service can show how many pages exist.

## Consequences

**Positive**
- A caller can jump to any page and knows the total.
- The query handler is a count and one page read.

**Negative**
- Skipping rows slows down as the page number grows, so the shape does not hold for a much larger catalog.
- A product added or discontinued between two requests can shift the pages.

**Neutral**
- A catalog much larger than 10,000 products should read by the last product seen; the spec and `performance.md` both say so.
- The round-trip budget covers commands only, so the count and the page read are two reads of one query.

## Links

- Spec: [[../spec.md]]
- SAD: [[../sad.md]] §8
- Related ADR: none
