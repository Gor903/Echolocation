# Irreversible decisions — {{GAME}}

> Template, phase 1. These five are fixed once the app is first
> uploaded. The gate is the human confirming them in writing; this file
> records what they confirmed and when, so the reasoning survives the
> conversation it was decided in.

Confirmed by {{CONFIRMED_BY}} on {{CONFIRMED_DATE}}.

| # | Decision | Value | Reversible? |
| --- | --- | --- | --- |
| 1 | App name | {{STORE_NAME}} | hard after publication, impossible after a rights complaint |
| 2 | Application id | `{{APPLICATION_ID}}` | never, once uploaded |
| 3 | Monetisation | {{PRICE_ANSWER}} | paid → free only |
| 4 | Signing key | `{{KEY_ALIAS}}`, {{CERT_OWNER}} | no key, no updates, ever |
| 5 | Default store language | {{LOCALE}} | never |

Two more are reversible on paper and expensive in practice, so they were
settled here as well:

| Decision | Value | Why it is settled early |
| --- | --- | --- |
| Minimum API | {{MIN_API}} | decides required icon formats and available platform features |
| Orientation | {{ORIENTATION}} | decides the whole UI layout and every screenshot's aspect ratio |

## Name collision research

{{NAME_RESEARCH_METHOD}}

> State exactly which stores and which registries were searched, and by
> what means — and then state plainly what was **not** done. Finding
> nothing in store search is not a trademark search, and the difference
> is the entire value of this section. A takedown after publication
> arrives when the application id is already fixed.

### Rejected candidates

| Candidate | Collided with |
| --- | --- |
| {{REJECTED_NAME}} | {{COLLISION}} |

### Selected

{{NAME_RATIONALE}}

### Listing keyword warning

{{KEYWORD_WARNING}}

> If the genre's well-known name is also someone's trademark, note the
> cap here and set `KEYWORD_CAPS` in `publishing/check-listing.py` to
> match. Repeating it through a listing is what triggers takedowns.

## Corrections

> Append, never rewrite. A decision that changed and the reason it
> changed — a minimum API raised, a name adjusted before first upload.
> After the first upload nothing in the table above can be corrected at
> all, and this section stops being possible.

{{CORRECTIONS}}
