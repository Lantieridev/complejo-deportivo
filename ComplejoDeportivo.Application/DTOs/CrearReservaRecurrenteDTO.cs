using System.ComponentModel.DataAnnotations;

namespace ComplejoDeportivo.Application.DTOs
{
    public class CrearReservaRecurrenteDTO
    {
        [Required]
        public int ClienteId { get; set; }
        [Required]
        public int CanchaId { get; set; }
        [Range(0, 6)]
        public int DiaSemana { get; set; }
        [Required]
        public TimeOnly HoraInicio { get; set; }
        [Required]
        public TimeOnly HoraFin { get; set; }
        [Required]
        public DateOnly FechaInicio { get; set; }
        [Required]
        public DateOnly FechaFin { get; set; }
    }
}
