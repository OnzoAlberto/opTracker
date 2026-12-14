namespace OpTracker.Api.Models;

/// <summary>utente autenticato (da Supabase Auth)</summary>
public record Identity(string Uid, string? Email, bool EmailConfirmed);
