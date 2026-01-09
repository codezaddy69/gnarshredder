Perfect—this map fits **C# / .NET 10** extremely well because the ecosystem *actively nudges you* toward these principles if you lean into the tooling.

Below is your **mental model, concretely applied to modern C# (.NET 10 / C# 13-era style)** with **idiomatic patterns, language features, and “do this / avoid this” guidance**.

---

# Mental Model → .NET 10 Application

---

## 1. **Correctness**

### Defensive Programming · Fail Fast

### In .NET 10

**Use**

* Guard clauses
* Argument validation helpers
* Exceptions for programmer errors
* `required` members
* Nullable Reference Types (NRT)

```csharp
public sealed class Player
{
    public required string Name { get; init; }

    public Player(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name;
    }
}
```

**Patterns**

* Validate at boundaries (controllers, public APIs)
* Trust internal code once validated
* Prefer exceptions over error codes

**Avoid**

* Swallowing exceptions
* Returning `null` instead of failing
* Defensive checks everywhere (noise)

---

## 2. **Clarity**

### Documentation-First · Readability · POLA

### In .NET 10

**Use**

* XML docs (`///`)
* Self-describing method names
* Explicit return types for public APIs
* Minimal APIs *with discipline*

```csharp
/// <summary>
/// Applies damage and returns whether the entity survived.
/// </summary>
public bool ApplyDamage(int amount)
```

**Tooling**

* IntelliSense is your first “user”
* `dotnet format`
* StyleCop / Roslyn analyzers

**POLA Example**

```csharp
// Good: obvious side effect
player.TakeDamage(10);

// Bad: surprising
player.Update(10); // updates WHAT?
```

---

## 3. **Structure**

### Separation of Concerns · SRP · Modularity

### In .NET 10

**Project-Level**

```
/Domain
/Application
/Infrastructure
/Presentation
```

**Class-Level**

```csharp
// Good
DamageCalculator
DamageApplier
HealthComponent

// Bad
PlayerManagerServiceHelperThing
```

**Use**

* Records for data
* Services for behavior
* Small focused classes

**Minimal APIs caveat**
Minimal ≠ Monolithic
Extract logic immediately.

---

## 4. **Reuse**

### DRY · Abstraction

### In .NET 10

**Use**

* Extension methods (carefully)
* Generic constraints
* Interfaces only when multiple implementations exist

```csharp
public interface IClock
{
    DateTimeOffset Now { get; }
}
```

**Golden Rule**

> Abstract *volatility*, not convenience.

**Avoid**

* Interfaces with one implementation
* Base classes “just in case”
* Over-generic helpers

---

## 5. **Restraint**

### KISS · YAGNI

### In .NET 10

**Use**

* Records instead of class hierarchies
* Pattern matching over polymorphism (when simpler)
* Plain methods over pipelines

```csharp
if (entity is Player p)
{
    p.GainXp(amount);
}
```

**Avoid**

* Premature microservices
* Overusing MediatR for simple flows
* Over-architecting “future-proof” systems

**Rule**

> If it’s not used *now*, it doesn’t exist.

---

## 6. **Stability**

### Encapsulation · Dependency Inversion

### In .NET 10

**Use**

* Constructor injection
* Internal visibility
* `sealed` by default
* Readonly fields

```csharp
public sealed class CombatService(IWeaponResolver weapons)
{
    private readonly IWeaponResolver _weapons = weapons;
}
```

**DI Best Practices**

* Depend on interfaces at boundaries
* Depend on concrete types internally
* Register lifetimes intentionally

```csharp
services.AddSingleton<IClock, SystemClock>();
services.AddScoped<CombatService>();
```

---

## Cross-Cutting .NET 10 Features That Help

### Language

* Nullable Reference Types (ON by default)
* `required` members
* Records & `with`
* Pattern matching
* Primary constructors

### Runtime & Tooling

* Roslyn analyzers
* `dotnet test` + coverage
* Source generators (advanced reuse)
* `internal` + `InternalsVisibleTo` for testing

---

## One-Screen Cheat Sheet

```
Correctness → Guards, NRT, Fail Fast
Clarity     → XML Docs, Names, Explicit APIs
Structure   → Small Classes, Layered Projects
Reuse       → Interfaces for Volatility
Restraint   → Records > Hierarchies
Stability   → DI, Encapsulation, sealed
```

---

## A Very “.NET-Native” Rule Set

If you follow just these, you’ll already be above average:

1. NRT always on
2. Validate at public boundaries only
3. One class = one reason to change
4. No interface without 2 implementations
5. `sealed` unless inheritance is intended
6. Extract logic out of controllers immediately
7. Measure before optimizing
8. Build and run with dotnet.exe to monitor stdio
9. Use extensive console logs for tracing debug.

---
