-- Para bases creadas con EnsureCreated (antes de usar migraciones): marca InitialCreate como
-- aplicada sin tocar los datos. Se ejecuta una sola vez, conectado a la base UrlShortener.
-- Si la base está vacía o no existe, no hace falta: el API la crea al arrancar.
SET NOCOUNT ON;
SET XACT_ABORT ON;

IF OBJECT_ID(N'dbo.ShortUrls') IS NULL
   OR OBJECT_ID(N'dbo.Clicks') IS NULL
   OR OBJECT_ID(N'dbo.IdBlockSequence') IS NULL
    THROW 50000, N'Faltan objetos del esquema inicial (ShortUrls, Clicks o IdBlockSequence); no se marcó nada.', 1;

BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.__EFMigrationsHistory') IS NULL
    CREATE TABLE [dbo].[__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );

IF NOT EXISTS (SELECT 1 FROM [dbo].[__EFMigrationsHistory] WHERE [MigrationId] = N'20261219045352_InitialCreate')
    INSERT INTO [dbo].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261219045352_InitialCreate', N'8.0.11');

COMMIT;
