using System.Diagnostics;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RefugiAsp.Data;
using RefugiAsp.DTOs;
using RefugiAsp.Models;

namespace RefugiAsp.Services;

public class AnimalService(ShelterContext context) {

    // a · GET /api/animals
    public async Task<IActionResult> GetTots() {
        List<Animal> llista = await context.Animals
            .OrderBy(a => a.AnimalId)
            .ToListAsync();
        return new OkObjectResult(llista);      // 200 + JSON. Una llista buida també és 200, no 404
    }

    // b · GET /api/animals/{id}
    public async Task<IActionResult> GetAnimal(int id) {
        // FindAsync busca per la clau primària
        Animal? animal = await context.Animals.FindAsync(id);
        if (animal == null) {
            return new NotFoundObjectResult($"No existeix l'animal {id}");     // 404
        }
        return new OkObjectResult(animal);      // 200
    }

    // c · GET /api/animals/disponibles/{especie}
    // L'espècie arriba com a TEXT de la URL: el servei la passa a enum
    public async Task<IActionResult> GetDisponibles(string text) {
        // true = sense distingir majúscules: gos, GOS i Gos valen.
        // Compte: TryParse també accepta números ("7" passa a (Especie)7, que no existeix).
        // L'IsDefined ho atura: sense, /disponibles/7 dona 200 amb una llista buida en comptes de 400
        if (!Enum.TryParse(text, true, out Especie especie) || !Enum.IsDefined(especie)) {
            return new BadRequestObjectResult($"L'espècie {text} no existeix");    // 400
        }

        var list = await context.Animals
            .Where(a => a.Especie == especie && !a.EstaAdoptat)
            .OrderBy(a => a.DataEntrada)        // la data més antiga primer: els que fa més que esperen
            .ToListAsync();
        return new OkObjectResult(list);      // 200, encara que no n'hi hagi cap
    }

    public async Task<IActionResult> CercaPerXip(string chipCode) {
        if (chipCode.Length != 15 || !chipCode.All(char.IsDigit)) {
            return new NotFoundObjectResult($"Invalid chip code '{chipCode}'");
        }

        var animal = context.Animals.FirstOrDefault(animal => animal.Xip.Codi == chipCode);

        if (animal == null) {
            return new NotFoundObjectResult($"Animal with xip '{chipCode}' not found");
        }

        return new OkObjectResult(animal);
    }

    public async Task<IActionResult> CercaPerNom(string? name) {
        if (name == null || name.Length < 2) {
            return new BadRequestObjectResult("Name must have at least 2 chars");
        }

        var animal = context.Animals
            // use EF.Functions.Like instead of turning into list to avoid copying all animals into memory
            .Where(animal => EF.Functions.Like(animal.Nom, $"%{name}%"))
            .ToListAsync();

        return new OkObjectResult(animal);
    }

    public async Task<IActionResult> CreateAnimal(AnimalDTO dto) {
        // si el DTO no compleix les anotacions, el controller ja retorna 400 sol
        if (await context.Animals.AnyAsync(p => p.Nom == dto.Nom)) {
            return new ConflictObjectResult($"Animal with that data already exists!");  // 409
        }

        var newAnimal = new Animal {
            Nom = dto.Nom,
            Especie = dto.Especie,
            EsFemella = dto.EsFemella,
            DataNaixement = dto.DataNaixement,
            Pes = dto.Pes,
            Xip = new Xip { Codi = dto.CodiXip }
        };

        context.Animals.Add(newAnimal);
        await context.SaveChangesAsync();

        return new ObjectResult(newAnimal) { StatusCode = 201 };
    }

    public bool CanviarMare(string childCode, string? motherCode) {
        var child = context.Animals.FirstOrDefault(animal => animal.Xip.Codi == childCode);
        if (child == null) {
            Console.WriteLine($"Child with xip '{childCode}' not found");
            return false;
        }

        if (motherCode == null) {
            child.Mare = null;
            context.SaveChanges();
            Console.WriteLine($"Removed mother for child {child.Nom}");
            return false;
        }

        var newMother = context.Animals.FirstOrDefault(animal => animal.Xip.Codi == motherCode);
        if (newMother == null) {
            Console.WriteLine($"Mother with chip {motherCode} doesn't exist!");
            return false;
        }

        if (!newMother.EsFemella) {
            Console.WriteLine($"Animal {newMother.Nom} is not female, cannot be mother");
            return false;
        }

        if (child.Mare == newMother) {
            Console.WriteLine($"Child {child.Nom} already has mother {newMother.Nom}");
            return false;
        }

        child.Mare = newMother;
        context.SaveChanges();
        Console.WriteLine($"Set mother for child {child.Nom} to {newMother.Nom}");
        return true;
    }

    public bool RegistrarCria(string motherCode, Animal child) {
        var mother = context.Animals.FirstOrDefault(animal => animal.Xip.Codi == motherCode);
        if (mother == null) {
            Console.WriteLine($"Mother with chip {motherCode} does not exist!");
            return false;
        }

        if (!mother.EsFemella) {
            Console.WriteLine($"Animal {mother.Nom} is not female, cannot have children");
            return false;
        }

        if (child.Especie != mother.Especie) {
            Console.WriteLine($"Child {child.Nom} is of species {child.Especie}, which does not match mother {mother.Nom}'s species {mother.Especie}");
            return false;
        }

        if (child.DataNaixement < mother.DataNaixement) {
            Console.WriteLine($"Child {child.Nom} has birth date {child.DataNaixement}, which is not after mother {mother.Nom}'s birth date {mother.DataNaixement}");
            return false;
        }

        if (context.Xips.Any(xip => xip.Codi == child.Xip.Codi)) {
            Console.WriteLine($"Chip {child.Xip.Codi} is already in use");
            return false;
        }

        mother.Cries.Add(child);

        context.SaveChanges();

        Console.WriteLine($"Registered child {child.Nom} for mother {mother.Nom}");

        return true;
    }

    private void GetDescendants(Animal animal, List<Animal> descendantList) {
        foreach (var child in animal.Cries) {
            descendantList.Add(child);
            GetDescendants(child, descendantList);
        }
    }

    public List<Animal> Descendants(string chipCode) {
        var animal = context.Animals.FirstOrDefault(animal => animal.Xip.Codi == chipCode);
        if (animal == null) {
            Console.WriteLine($"Animal with chip {chipCode} does not exist!");
            return new List<Animal>();
        }

        var descendantList = new List<Animal>();
        GetDescendants(animal, descendantList);
        return descendantList;
    }

    public void CalcularDespesaMes() {
        var expenseBySpecies = new Dictionary<Especie, decimal> {
            [Especie.GOS] = 60,
            [Especie.GAT] = 40,
            [Especie.CONILL] = 15,
            [Especie.AU] = 10,
            [Especie.ALTRES] = 20,
        };

        var nonAdoptedAnimals = context.Animals.Where(a => a.EstaAdoptat == false).ToList();

        var totalExpense = 0m;

        Animal? expensiveAnimal = null;
        var expensiveAnimalPrice = 0m;

        foreach (var animal in nonAdoptedAnimals) {
            var previousExpense = animal.DespesaAcumulada;
            var expense = expenseBySpecies[animal.Especie];

            var hasVolunteers = animal.Voluntaris.Count > 0;
            if (hasVolunteers) {
                // reduce by 10%
                expense *= 0.9m;
            }

            var isEightOrOlder = DateTime.Today.Year - animal.DataNaixement.Year >= 8;
            if (isEightOrOlder) {
                // add 30%
                expense *= 1.3m;
            }

            var children = 0;
            // if (animal.Nom == "Nala") {
            //     Console.WriteLine(string.Join(", ", animal.Cries));
            // }
            foreach (var child in animal.Cries) {

                // add 10% for each unadopted child
                if (child.EstaAdoptat) {
                    continue;
                }
                expense *= 1.1m;
                children++;
            }


            animal.DespesaAcumulada += expense;
            totalExpense += expense;

            if (expensiveAnimal == null || expensiveAnimalPrice < expense) {
                expensiveAnimal = animal;
                expensiveAnimalPrice = expense;
            }

            Console.WriteLine($"Animal {animal.Nom}: Previous expense: {previousExpense}, New expense: {expense}, Total accumulated expense: {animal.DespesaAcumulada}\n\tModifiers applied: {(hasVolunteers ? "Has volunteers (-10%)" : "")} {(isEightOrOlder ? "8 years or older (+30%)" : "")} {(children > 0 ? $"Unadopted children: {children} (+10% each)" : "")}");
        }

        // 3: extra
        Console.WriteLine($"Total month expense: {totalExpense}\n\tMost expensive animal: {expensiveAnimal} (${expensiveAnimalPrice})");

        context.SaveChanges();
    }

    public async Task<IActionResult> DeleteAnimal(int id) {
        var animalToDelete = await context.Animals.FindAsync(id);
        if (animalToDelete == null) {
            return new NotFoundObjectResult($"No animal found with id {id}");
        }

        if (animalToDelete.EstaAdoptat == true || animalToDelete.Cries.Count > 0) {
            return new ConflictObjectResult($"Animal is already adopted!");
        }

        var animalChip = animalToDelete.Xip;

        // context.Xips.Remove(animalChip);
        context.Animals.Remove(animalToDelete);
        await context.SaveChangesAsync();

        return new NoContentResult(); // 204
    }

    internal async Task<IActionResult> UpdateAnimal(int id, string? name, double? weight) {
        var animalToUodate = await context.Animals.FindAsync(id);
        if (animalToUodate == null) {
            return new NotFoundObjectResult($"No animal found with id {id}");
        }

        if (name == null && weight == null) {
            return new BadRequestObjectResult($"At least one parameter (name or weight) must be provided for update");
        }

        if (name != null) {
            animalToUodate.Nom = name;
        }

        if (weight != null) {
            if (weight < 0.1 || weight > 100) {
                return new BadRequestObjectResult($"Weight must be between 0.1 and 100");
            }
            animalToUodate.Pes = weight.Value;
        }

        await context.SaveChangesAsync();
        return new OkObjectResult(animalToUodate);
    }
}