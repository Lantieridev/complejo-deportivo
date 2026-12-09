namespace ComplejoDeportivo.Application.DTOs
{
    public class GrillaDisponibilidadDTO
    {
        public int ComplejoId { get; set; }
        public DateOnly Fecha { get; set; }
        public List<CanchaGrillaDTO> Canchas { get; set; } = new();
    }

    public class CanchaGrillaDTO
    {
        public int CanchaId { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public List<BloqueHorarioGrillaDTO> Bloques { get; set; } = new();
    }

    public class BloqueHorarioGrillaDTO
    {
        public TimeOnly HoraInicio { get; set; }
        public TimeOnly HoraFin { get; set; }
        public bool Disponible { get; set; }
    }
}
