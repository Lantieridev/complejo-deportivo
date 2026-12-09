-- Migration: 004_add_pendiente_pago_and_expiracion.sql
-- Issue: #25 (Seña o prepago obligatorio para confirmar reserva)
-- NOTE: Do NOT apply automatically to production; requires owner approval.

IF NOT EXISTS (SELECT 1 FROM dbo.EstadoReserva WHERE Nombre = 'PendientePago')
BEGIN
    INSERT INTO dbo.EstadoReserva (Nombre) VALUES ('PendientePago');
END
GO

IF COL_LENGTH('dbo.Reserva', 'ExpiraEn') IS NULL
BEGIN
    ALTER TABLE dbo.Reserva
        ADD ExpiraEn DATETIME NULL;
END
GO
