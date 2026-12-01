using System;
using System.Diagnostics;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RefugiAsp.Data;
using RefugiAsp.Models;

namespace RefugiAsp.Services;

public class AdoptantService(ShelterContext context) {
    private readonly ShelterContext _context = context;

    // ASP · S1 · e · GET /api/adoptants/{dni}/animals
    public async Task<IActionResult> GetAnimals(string dni) {
        var adoptant = await _context.Adoptants.FirstOrDefaultAsync(a => a.DNI == dni);
        if (adoptant == null) {
            return new NotFoundObjectResult($"No hi ha cap adoptant amb el DNI {dni}");    // 404
        }
        // adoptant.Animals el carrega el lazy loading. Un adoptant sense animals: 200 amb [], no 404
        return new OkObjectResult(adoptant.Animals);    // 200
    }

    public async Task<IActionResult> Adoptar(string dni, string chipCode) {
        var adoptant = _context.Adoptants.FirstOrDefault(adoptant => adoptant.DNI == dni);
        if (adoptant == null) {
            return new NotFoundObjectResult($"Couldn't find adoptant with DNI: {dni}");
        }

        var animal = _context.Animals.FirstOrDefault(animal => animal.Xip.Codi == chipCode);
        if (animal == null) {
            return new NotFoundObjectResult($"Couldn't find animal with chip: {chipCode}");
        }

        if (animal.EstaAdoptat) {
            return new ConflictObjectResult($"Animal with chip {chipCode} is already adopted");
        }

        if (animal.Especie == Especie.GOS && adoptant.TeJardi == false) {
            return new BadRequestObjectResult($"Adopting a dog requires a yard!");
        }

        // extra: max 3 animals
        if (adoptant.Animals.Count == 3) {
            return new ConflictObjectResult($"You can only adopt up to 3 animals!");
        }

        animal.EstaAdoptat = true;
        animal.DataAdopcio = DateTime.UtcNow;

        adoptant.Animals.Add(animal);
        animal.Voluntaris.Clear();

        await _context.SaveChangesAsync();

        return new OkObjectResult($"Successfully adopted {animal.Nom}");
    }

    public bool Retornar(string chipCode) {
        var animal = _context.Animals.FirstOrDefault(animal => animal.Xip.Codi == chipCode);
        if (animal == null) {
            Debug.WriteLine($"Couldn't find animal with chip: {chipCode}");
            return false;
        }

        if (animal.EstaAdoptat == false || animal.Adoptant == null) {
            Debug.WriteLine($"Animal with chip {chipCode} is not adopted");
            return false;
        }

        animal.Adoptant.Animals.Remove(animal);
        animal.Adoptant = null;
        animal.EstaAdoptat = false;
        animal.DataAdopcio = null;

        Debug.WriteLine($"Success: Returned animal with chip {chipCode}");

        _context.SaveChanges();

        return true;
    }

    public void LlistaAdoptants(int minAnimals) {
        var query = from adoptant in _context.Adoptants
                    where adoptant.Animals.Count >= minAnimals
                    orderby adoptant.Animals.Count
                    select adoptant;

        var resultList = query.ToList();

        Debug.WriteLine("Adoptants list:");
        foreach (var item in resultList) {
            Debug.WriteLine($"{item.Nom}, ({item.Animals.Count})");
        }

    }

}
