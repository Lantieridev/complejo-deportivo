-- Migration: 002_add_tarifa_dia_semana.sql
-- Issue: #28 (Tarifa diferencial por fin de semana / día de la semana)
-- NOTE: Do NOT apply automatically to production; requires owner approval.

IF COL_LENGTH('dbo.Tarifa', 'DiaSemana') IS NULL
BEGIN
    ALTER TABLE dbo.Tarifa
        ADD DiaSemana INT NULL;
END
GO
