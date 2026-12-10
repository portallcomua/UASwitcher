# Dictionary sources and redistribution

## Current bundled lists
The first native .NET build carries forward the small legacy word lists from this repository as plain UTF-8 files:
- uk_words.txt: 2,057 tokens
- en_words.txt: 392 tokens

These are only a bootstrap set, not the final language coverage.

## Candidate Ukrainian source
slavkaa/ukraine_dictionary v.10 reports 29,897 lemmas and 405,363 inflected forms. Its README grants use, modification, redistribution, sublicensing and sale of modified or processed copies, provided the copyright notice and conditions are included in copies or substantial portions. Before bundling its archive, retain the upstream README/license text in THIRD-PARTY-NOTICES and validate the actual archive contents and provenance.

Source: https://github.com/slavkaa/ukraine_dictionary
Dataset archive: https://github.com/slavkaa/ukraine_dictionary/blob/master/Full_pack_v.10.zip

## English source candidate
dwyl/english-words provides an English word list under the Unlicense/public-domain dedication. If adopted, retain its LICENSE.md and source attribution in THIRD-PARTY-NOTICES.

Source: https://github.com/dwyl/english-words

## Sources deliberately not bundled
The VESUM data in brown-uk/dict_uk is licensed CC BY-NC-SA 4.0. That non-commercial condition is incompatible with distributing it as part of a paid PRO product without separate permission or a commercial license. Do not bundle VESUM data in either edition until written permission covering commercial redistribution is obtained.

Source: https://github.com/brown-uk/dict_uk

The dictionary generator/software in brown-uk/dict_uk is GPL-3.0-or-later. Do not incorporate its generator code into this project unless the licensing implications are reviewed separately.

## Required follow-up
1. Inspect the candidate Ukrainian archive's internal structure and exact notice.
2. Convert only its permitted word-form field into a normalized, sorted UTF-8 list.
3. Verify counts, duplicate handling, apostrophes, hyphens and proper-name filtering.
4. Import the expanded list through the dictionary build pipeline and publish exact attribution.
