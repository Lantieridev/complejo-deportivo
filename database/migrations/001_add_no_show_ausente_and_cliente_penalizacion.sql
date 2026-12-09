-- Migration: 001_add_no_show_ausente_and_cliente_penalizacion.sql
-- Issue: #24 (Registro de ausencias y penalización)
-- NOTE: Do NOT apply automatically to production; requires owner approval.

IF NOT EXISTS (SELECT 1 FROM dbo.EstadoReserva WHERE Nombre = 'Ausente')
BEGIN
    INSERT INTO dbo.EstadoReserva (Nombre) VALUES ('Ausente');
END
GO

IF COL_LENGTH('dbo.Cliente', 'CantidadAusencias') IS NULL
BEGIN
    ALTER TABLE dbo.Cliente
        ADD CantidadAusencias INT NOT NULL CONSTRAINT DF_Cliente_CantidadAusencias DEFAULT (0);
END
GO

IF COL_LENGTH('dbo.Cliente', 'BloqueadoHasta') IS NULL
BEGIN
    ALTER TABLE dbo.Cliente
        ADD BloqueadoHasta DATETIME NULL;
END
GO
