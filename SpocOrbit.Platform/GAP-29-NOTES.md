# GAP-29 — IMG-003 (Non-Optimal Dimensions) now reports (notes)

Backend only. Decision **D8 = add the check** (not "drop for Phase 1"). IMG-003 compares an image's natural size with its `width`/`height` attributes; before this change nothing wrote `seo_page_images.natural_width/natural_height`, so the rule never fired.

## What changed
| Area | Change |
|---|---|
| Port (`PageFetchLimits`, `FetchedPage`) | Additive optional trailing members: `ImagePrefixBytes = 0` and `BodyPrefix = null`. Existing callers are unchanged. |
| Fetcher (`SafeHttpPageFetcher`) | For a 2xx `image/*` response (not SVG) and `ImagePrefixBytes > 0`, reads at most that many leading bytes (hard cap 64 KB) in the **same** SSRF-guarded GET, inside the existing timeout, then disposes the response. `ResponseBytes` stays the declared Content-Length (IMG-002 unchanged). |
| Parser (`Seo/Links/ImageDimensionReader`) | Pure, bounded: PNG IHDR, GIF logical screen, JPEG SOFn (skips C4/C8/CC), WebP VP8/VP8L/VP8X. Format from magic bytes. 0 or implausible sizes (> 65,535; VP8X > 2^24) are rejected. Anything else is "unknown". |
| Validator (`LinkImageValidator`) | `CheckImageAsync(url, headerBytes, ct)` overload; `ImageCheckResult` gains `NaturalWidth`, `NaturalHeight`, `HeaderBytesRead`. A header that cannot be parsed never changes the image status. |
| Service (`LinksImagesService.ValidateAsync`) | Per-run byte budget; dimensions mapped into `LinksImagesImageCheckSave`. |
| Repository (`SaveImageChecksAsync`) | Also sets `natural_width` / `natural_height` (same tenant/audit filter, same `image_status = 0` guard). |
| Options (`Analysis:LinksImages`) | `ImageHeaderMaxBytes` (65,536; 0 disables), `MaxImageHeaderBytesPerRun` (64 MB; 0 disables). |

## Limits
- No extra request per image, so `MaxValidationsPerRun` / `MaxImagesPerAudit` are unchanged; the extra **bytes** are capped by `MaxImageHeaderBytesPerRun`. Once used up, the remaining images are validated from headers only. Concurrent checks may overshoot by at most `MaxConcurrency × ImageHeaderMaxBytes`.

## Versioning and contract impact
- No route, response shape or DB change; no migration (columns exist since V035). `naturalWidth/naturalHeight` in the images list, issue detail and export are now filled in.
- Rule catalog stays `1.0.0`: IMG-003's definition is unchanged, only its input now exists.
- Behaviour: new runs start reporting IMG-003, so image issue counts and KPIs go up (release notes).

## Limitations / assumptions
- Audits analysed before this change keep null dimensions (checked images are never re-checked; no backfill).
- Dimensions come from `src` only: a large `src` with a correct responsive `srcset`/`sizes` can be a false positive.
- JPEG EXIF orientation is ignored (a 90° rotated photo reports swapped width/height).
- SVG, AVIF, ICO and other formats are not read (null dimensions, no IMG-003).
- Abandoning the body after the prefix closes that connection (no HTTP Range requests, which servers support unevenly).
- Image URLs and bytes are not logged.

## Tests
- `ImageDimensionReaderTests`: each supported format; SVG and truncated headers are unknown.
- `LinkImageValidatorTests.Image_ReadsNaturalDimensionsFromHeaderBytes_OnlyWhenAsked`.
- `LinksImagesServiceTests`: an image displayed at 10×10 with a 400×400 header is saved with its dimensions and reported as IMG-003; a used-up budget stops header reads.

## Rollback
Set `Analysis:LinksImages:ImageHeaderMaxBytes=0` (or `MaxImageHeaderBytesPerRun=0`): validation is headers-only again and IMG-003 stops reporting. No data to remove.
