-- Дополнительные объекты базы данных для учётной записи и связи с квартирой.
-- Выполняется приложением автоматически при запуске (AuthService.EnsureStorage),
-- но скрипт полезен для ручной подготовки базы на сервере.

IF OBJECT_ID('dbo.Users_KURS', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Users_KURS
    (
        Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Users_KURS PRIMARY KEY,
        Login NVARCHAR(14) NOT NULL CONSTRAINT UQ_Users_KURS_Login UNIQUE,
        PasswordHash NVARCHAR(64) NOT NULL,
        Role NVARCHAR(20) NOT NULL,
        IsActive BIT NOT NULL CONSTRAINT DF_Users_KURS_IsActive DEFAULT 1,
        ApartmentId INT NULL CONSTRAINT FK_Users_KURS_Apartments
            FOREIGN KEY REFERENCES dbo.Apartments_KURS(Id)
    );
END
GO

IF COL_LENGTH('dbo.Apartments_KURS', 'Tenants') IS NULL
BEGIN
    ALTER TABLE dbo.Apartments_KURS ADD Tenants NVARCHAR(500) NULL;
END
GO

UPDATE dbo.Apartments_KURS
SET Tenants = Owner
WHERE Tenants IS NULL OR LTRIM(RTRIM(Tenants)) = '';
GO

-- Хэши совпадают со встроенными учебными записями приложения.
IF NOT EXISTS (SELECT 1 FROM dbo.Users_KURS WHERE Login = 'admin')
    INSERT INTO dbo.Users_KURS (Login, PasswordHash, Role, IsActive, ApartmentId)
    VALUES ('admin', '2069acc3c724c507f5c2b6602ea6de073bdc9db132ba24aa060542f368133cd0', N'Администратор', 1, NULL);
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Users_KURS WHERE Login = 'operator')
    INSERT INTO dbo.Users_KURS (Login, PasswordHash, Role, IsActive, ApartmentId)
    VALUES ('operator', '324cf413d97a00769abc2cbb669b12e3d194b930e8195d060d1b76f1d9aa607d', N'Оператор', 1, NULL);
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Users_KURS WHERE Login = 'user')
    INSERT INTO dbo.Users_KURS (Login, PasswordHash, Role, IsActive, ApartmentId)
    VALUES ('user', '6c423d78a4a210246edce5cd111e13db8b824bb47136e0e77de9052d9b7bf7ad',
            N'Пользователь', 1, (SELECT TOP 1 Id FROM dbo.Apartments_KURS ORDER BY Number));
GO

UPDATE dbo.Users_KURS
SET ApartmentId = (SELECT TOP 1 Id FROM dbo.Apartments_KURS ORDER BY Number)
WHERE Login = 'user' AND ApartmentId IS NULL;
GO
