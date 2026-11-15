IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115181452_InitialCatalog'
)
BEGIN
    CREATE TABLE [Categories] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(100) NOT NULL,
        CONSTRAINT [PK_Categories] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115181452_InitialCatalog'
)
BEGIN
    CREATE TABLE [Products] (
        [Id] uniqueidentifier NOT NULL,
        [CategoryId] int NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [Description] nvarchar(4000) NULL,
        [Specifications] nvarchar(max) NOT NULL,
        [Price] decimal(18,2) NOT NULL,
        [IsActive] bit NOT NULL,
        [RowVersion] rowversion NULL,
        CONSTRAINT [PK_Products] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Products_Price_Positive] CHECK ([Price] > 0),
        CONSTRAINT [CK_Products_Specifications_IsJson] CHECK (ISJSON([Specifications]) = 1),
        CONSTRAINT [FK_Products_Categories_CategoryId] FOREIGN KEY ([CategoryId]) REFERENCES [Categories] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115181452_InitialCatalog'
)
BEGIN
    CREATE TABLE [ProductImages] (
        [Id] uniqueidentifier NOT NULL,
        [ProductId] uniqueidentifier NOT NULL,
        [BlobName] nvarchar(300) NOT NULL,
        [ContentType] nvarchar(100) NOT NULL,
        [SizeBytes] bigint NOT NULL,
        [CreatedUtc] datetimeoffset NOT NULL,
        CONSTRAINT [PK_ProductImages] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_ProductImages_Size] CHECK ([SizeBytes] > 0 AND [SizeBytes] <= 5242880),
        CONSTRAINT [FK_ProductImages_Products_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115181452_InitialCatalog'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Name') AND [object_id] = OBJECT_ID(N'[Categories]'))
        SET IDENTITY_INSERT [Categories] ON;
    EXEC(N'INSERT INTO [Categories] ([Id], [Name])
    VALUES (1, N''Widgets''),
    (2, N''Gadgets''),
    (3, N''Accessories'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Name') AND [object_id] = OBJECT_ID(N'[Categories]'))
        SET IDENTITY_INSERT [Categories] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115181452_InitialCatalog'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'CategoryId', N'Description', N'IsActive', N'Name', N'Price', N'Specifications') AND [object_id] = OBJECT_ID(N'[Products]'))
        SET IDENTITY_INSERT [Products] ON;
    EXEC(N'INSERT INTO [Products] ([Id], [CategoryId], [Description], [IsActive], [Name], [Price], [Specifications])
    VALUES (''00882d8e-3c45-42bf-be1b-1ab1ee6702c0'', 2, N''Gadget Home: part of the WidgetCo demo catalog.'', CAST(1 AS bit), N''Gadget Home'', 129.0, N''{"Power":"230 V"}''),
    (''1432695a-98bb-4179-8138-ccddfdc1fbf9'', 3, N''Spare Battery: part of the WidgetCo demo catalog.'', CAST(1 AS bit), N''Spare Battery'', 18.0, N''{"Capacity":"2000 mAh"}''),
    (''31a6b8a4-0f91-4d0e-b51d-596f2ba1c9ac'', 1, N''Widget Pro: part of the WidgetCo demo catalog.'', CAST(1 AS bit), N''Widget Pro'', 19.95, N''{"Weight":"250 g","Colour":"Graphite"}''),
    (''38e56cdc-ef6b-4b95-b288-4fbf53bd7b10'', 2, N''Gadget Smart: part of the WidgetCo demo catalog.'', CAST(1 AS bit), N''Gadget Smart'', 99.95, N''{"Connectivity":"Bluetooth 5.3"}''),
    (''52b90b75-5f84-4a14-a313-a9a3c2bbc474'', 2, N''Gadget Travel: part of the WidgetCo demo catalog.'', CAST(1 AS bit), N''Gadget Travel'', 45.0, N''{"Size":"10 x 6 cm"}''),
    (''74a1f5d5-1284-45df-9f35-c0f2ea04d923'', 1, N''Widget Max: part of the WidgetCo demo catalog.'', CAST(1 AS bit), N''Widget Max'', 39.5, N''{"Weight":"600 g","Colour":"Black"}''),
    (''8796756f-abd3-4c91-bdb5-ab73f98f88b5'', 1, N''Widget Kids: part of the WidgetCo demo catalog.'', CAST(1 AS bit), N''Widget Kids'', 7.49, N''{"Age":"6\u002B"}''),
    (''904b4979-eb20-4b0f-90f9-3440f9a949eb'', 3, N''Cleaning Kit: part of the WidgetCo demo catalog.'', CAST(1 AS bit), N''Cleaning Kit'', 6.5, N''{}''),
    (''981cf381-1abe-42a6-9feb-07e313069f09'', 3, N''Widget Case: part of the WidgetCo demo catalog.'', CAST(1 AS bit), N''Widget Case'', 12.95, N''{"Fits":"Widget Pro, Widget Max"}''),
    (''9dcb5e85-1a5d-499c-9f4f-7d398101d47d'', 1, N''Widget Turbo: part of the WidgetCo demo catalog.'', CAST(1 AS bit), N''Widget Turbo'', 49.99, N''{"Speed":"3000 rpm"}''),
    (''a5d148e2-8044-47f4-b75f-8c7ff119fae6'', 3, N''Wall Mount: part of the WidgetCo demo catalog.'', CAST(1 AS bit), N''Wall Mount'', 15.0, N''{"Screws":"Included"}''),
    (''b41c2a18-8812-4247-b040-55bab53e5553'', 1, N''Widget Duo: part of the WidgetCo demo catalog.'', CAST(1 AS bit), N''Widget Duo'', 27.0, N''{"Pieces":"2"}''),
    (''c4324d06-52a0-4ad6-b643-a006bab3efb4'', 2, N''Gadget Air: part of the WidgetCo demo catalog.'', CAST(1 AS bit), N''Gadget Air'', 79.0, N''{"Battery":"3000 mAh","Weight":"120 g"}''),
    (''cb57b786-e7f3-40ef-b9b7-34476d96777d'', 3, N''Charging Cable: part of the WidgetCo demo catalog.'', CAST(1 AS bit), N''Charging Cable'', 8.95, N''{"Length":"1 m","Connector":"USB-C"}''),
    (''d0d3442d-e560-42d6-b36c-fd706d1a2e57'', 1, N''Widget Eco: part of the WidgetCo demo catalog.'', CAST(1 AS bit), N''Widget Eco'', 14.95, N''{"Material":"Recycled plastic"}''),
    (''dac16e2a-3668-4ff3-a19a-22df211ba5d1'', 1, N''Widget Classic (discontinued): part of the WidgetCo demo catalog.'', CAST(0 AS bit), N''Widget Classic (discontinued)'', 11.95, N''{}''),
    (''f1a37d18-d5b0-4bdd-aaa1-af23cf962dbc'', 3, N''Gift Wrap: part of the WidgetCo demo catalog.'', CAST(1 AS bit), N''Gift Wrap'', 2.95, N''{}''),
    (''f42129e9-e423-472f-81fc-2eb3ecc86c6e'', 2, N''Gadget Lite: part of the WidgetCo demo catalog.'', CAST(1 AS bit), N''Gadget Lite'', 24.95, N''{"Battery":"800 mAh"}''),
    (''facfcf2e-00df-46a2-b950-c68b42af352d'', 2, N''Gadget One: part of the WidgetCo demo catalog.'', CAST(1 AS bit), N''Gadget One'', 59.0, N''{"Battery":"2000 mAh"}''),
    (''ffca1a31-1c2b-4c2b-ada4-a870c5fffa77'', 1, N''Widget Mini: part of the WidgetCo demo catalog.'', CAST(1 AS bit), N''Widget Mini'', 9.95, N''{"Weight":"90 g","Colour":"White"}'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'CategoryId', N'Description', N'IsActive', N'Name', N'Price', N'Specifications') AND [object_id] = OBJECT_ID(N'[Products]'))
        SET IDENTITY_INSERT [Products] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115181452_InitialCatalog'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Categories_Name] ON [Categories] ([Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115181452_InitialCatalog'
)
BEGIN
    CREATE INDEX [IX_ProductImages_ProductId] ON [ProductImages] ([ProductId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115181452_InitialCatalog'
)
BEGIN
    CREATE INDEX [IX_Products_CategoryId_IsActive] ON [Products] ([CategoryId], [IsActive]) INCLUDE ([Name], [Price]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115181452_InitialCatalog'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261115181452_InitialCatalog', N'10.0.15');
END;

COMMIT;
GO

