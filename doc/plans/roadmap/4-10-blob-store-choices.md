# Blob store choices

Phase 4, item 10.

## Built

- `BlobStore:Provider` picks an S3-compatible store or a Google Cloud Storage bucket, which covers Firebase Storage, with Application Default Credentials ([ADR 0139](../../decisions/0139-google-cloud-storage-blob-store.md), issue 476).

## Not built

- The AppHost or the compose file running on Cloud Storage.
- Copying photos from one store to another.

## Not checked

- A run against a real Google bucket.
