# EF Core packages pinned to 9.0.0 on a net10.0 target

The API targets `net10.0` (the current .NET LTS), but `Pomelo.EntityFrameworkCore.MySql` — the MySQL/MariaDB provider for EF Core — has no release built against EF Core 10 as of this writing; its latest stable (9.0.0) targets EF Core 9. Rather than drop to an older, sooner-to-be-unsupported target framework (net8.0/net9.0) to match Pomelo, `Microsoft.EntityFrameworkCore.Design` and `Microsoft.EntityFrameworkCore.InMemory` are explicitly pinned to `9.0.0` alongside Pomelo, while the app itself still runs on the net10.0 runtime — EF Core 9 libraries run fine on a newer runtime.

Revisit this pin (bump all three back to a matching 10.x version) once Pomelo ships EF Core 10 support.
