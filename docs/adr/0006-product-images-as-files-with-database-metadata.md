# Product images are files behind an image-store interface, with metadata rows in MySQL

Each Product has one or more pictures. The picture bytes are stored as files, not in the database, and a `ProductImage` table holds one row per picture with the file's storage key and display metadata. Reads and writes go through an `IProductImageStore` interface, so the storage backend can change without touching pages, schema, or tests.

## Decisions

- **Files, not BLOB columns.** MySQL BLOBs bloat backups and replication, push useful pages out of the buffer pool, cannot be served or cached by a CDN directly, and turn every image view into a database read. A table row holds only a `StorageKey` (e.g. `products/42/a91c3e.svg`), never a URL, so moving storage never edits data.
- **`IProductImageStore`** (`SaveAsync`, `OpenAsync`, `GetUrl`) is the only code that knows where files live. The first implementation writes to a configured folder (`ProductImages:Root`) outside `wwwroot` and is gitignored. The app serves it under `/media/product-images/` with a one-year `immutable` cache header. A cloud implementation (S3 or Azure Blob behind a CDN) can replace it later by changing only `GetUrl` and the store class. This is the same swap-without-reshaping pattern as ADR 0003.
- **Content-hashed filenames.** A changed picture gets a new name, so long caching can never serve a stale image.
- **One row per picture** in `ProductImage` (`ProductId`, `StorageKey`, `IsPrimary`, `SortOrder`, `AltText`, `Width`, `Height`), cascade-deleted with the Product.
- **Exactly one Primary Image is split between database and code.** A stored generated column `PrimaryOwner = IF(IsPrimary, ProductId, NULL)` carries a unique index. MySQL allows many NULLs in a unique index, so the database guarantees at most one primary per Product, and since the flag sits on the Product's own image row it can never point at another Product's picture. "At least one" cannot be enforced in MySQL, so the seeder and future upload screen must always set one, and a test fails if any Product lacks one. Gallery order is the primary first, then `SortOrder`, then `Id`. `SortOrder` has no unique index, so reordering never trips over it.
- **Seeded images are generated placeholders** (small SVGs drawn by the seeder through the store), so the repo holds no binary files and a fresh clone gets a full catalog on first run. Real photos replace them by changing files only.
- **Out of scope for now:** resized derivatives and `srcset` (only useful once real raster photos exist), an upload UI (a Staff Portal feature), and orphan-file cleanup.

## Alternatives considered

- **`Product.PrimaryImageId` pointer.** Cheap to change and a simple grid join, but it creates a circular foreign key between Product and ProductImage. MySQL has no deferred constraints, so a required pointer cannot be inserted without disabling FK checks, and a composite foreign key to guarantee same-product still needs a nullable column plus two-step inserts and deletes.
- **Primary = lowest `SortOrder`, no flag.** One concept, but "make this the main picture" means rewriting order values, and the unique index it needed made shifting rows awkward.

## Consequences

- The tables are created by a migration. `PrimaryOwner` needs `HasComputedColumnSql(..., stored: true)` in Pomelo, to be verified with a test early.
- Deleting a Primary Image needs application logic (promote another picture, or refuse); the database will not block it.
- Pages must handle a Product with no pictures by showing a neutral placeholder tile.
