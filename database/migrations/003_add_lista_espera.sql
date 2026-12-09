-- Migration: 003_add_lista_espera.sql
-- Issue: #26 (Lista de espera y notificación al liberarse un horario)
-- NOTE: Do NOT apply automatically to production; requires owner approval.

IF OBJECT_ID('dbo.ListaEspera', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.ListaEspera (
        ListaEsperaID INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        ClienteID INT NOT NULL,
        CanchaID INT NOT NULL,
        Fecha DATE NOT NULL,
        HoraInicio TIME NOT NULL,
        HoraFin TIME NOT NULL,
        Notificado BIT NOT NULL CONSTRAINT DF_ListaEspera_Notificado DEFAULT (0),
        FechaCreacion DATETIME NOT NULL CONSTRAINT DF_ListaEspera_FechaCreacion DEFAULT (GETUTCDATE())
    );
END
GO
