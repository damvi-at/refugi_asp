using System;
using System.ComponentModel.DataAnnotations;
using RefugiAsp.Models;

namespace RefugiAsp.DTOs;

public class AnimalDTO {

    [Required, MaxLength(50)] public required string Nom { get; set; }
    [Required] public required Especie Especie { get; set; }
    public bool EsFemella { get; set; }
    public DateTime DataNaixement { get; set; }
    [Range(0.1, 100)] public double Pes { get; set; }
    [Required, Length(15, 15)] public required string CodiXip { get; set; }
}
