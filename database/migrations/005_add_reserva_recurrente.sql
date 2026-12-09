-- Migration: 005_add_reserva_recurrente.sql
-- Issue: #27 (Reservas recurrentes / turno fijo semanal)
-- NOTE: Do NOT apply automatically to production; requires owner approval.

IF OBJECT_ID('dbo.ReservaRecurrente', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.ReservaRecurrente (
        ReservaRecurrenteID INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        ClienteID INT NOT NULL,
        CanchaID INT NOT NULL,
        DiaSemana INT NOT NULL,
        HoraInicio TIME NOT NULL,
        HoraFin TIME NOT NULL,
        FechaInicio DATE NOT NULL,
        FechaFin DATE NOT NULL,
        Activa BIT NOT NULL CONSTRAINT DF_ReservaRecurrente_Activa DEFAULT (1),
        FechaCreacion DATETIME NOT NULL CONSTRAINT DF_ReservaRecurrente_FechaCreacion DEFAULT (GETUTCDATE())
    );
END
GO

IF COL_LENGTH('dbo.Reserva', 'ReservaRecurrenteID') IS NULL
BEGIN
    ALTER TABLE dbo.Reserva
        ADD ReservaRecurrenteID INT NULL;
END
GO
