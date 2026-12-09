-- Migration: 006_add_participante_reserva_and_publica.sql
-- Issues: #29 (División de pago entre jugadores) & #30 (Partidos públicos abiertos)
-- NOTE: Do NOT apply automatically to production; requires owner approval.

IF OBJECT_ID('dbo.ParticipanteReserva', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.ParticipanteReserva (
        ParticipanteReservaID INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        ReservaID INT NOT NULL,
        ClienteID INT NULL,
        NombreInvitado NVARCHAR(120) NULL,
        EmailInvitado NVARCHAR(150) NULL,
        MontoAsignado DECIMAL(18,2) NOT NULL,
        Pagado BIT NOT NULL CONSTRAINT DF_ParticipanteReserva_Pagado DEFAULT (0)
    );
END
GO

IF COL_LENGTH('dbo.Reserva', 'EsPublica') IS NULL
BEGIN
    ALTER TABLE dbo.Reserva
        ADD EsPublica BIT NOT NULL CONSTRAINT DF_Reserva_EsPublica DEFAULT (0),
            CuposDisponibles INT NOT NULL CONSTRAINT DF_Reserva_CuposDisponibles DEFAULT (0);
END
GO
