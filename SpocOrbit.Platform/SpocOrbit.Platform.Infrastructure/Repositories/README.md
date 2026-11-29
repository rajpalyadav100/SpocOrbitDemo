# Repositories

Dapper-based repository implementations (the "out" side of the hexagon), one per aggregate.
They build on `PersistentAdapters/SqlServer/DapperDataAccess`, are aggregated by
`Containers/RepositoryContainer`, and are registered in `Extensions/BuilderExtensions`.
Populated per feature ticket.
