using KannadaTutor.App.Data;
using KannadaTutor.App.Models;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace KannadaTutor.App.Services;

public class LocalDbService
{
    private readonly AppDbContext _db;

    public LocalDbService(AppDbContext db)
    {
        _db = db;
        _db.Database.EnsureCreated();
        SeedPhrasesIfNeeded();
    }

    private void SeedPhrasesIfNeeded()
    {
        if (_db.Phrases.Any()) return;

        try
        {
            using var stream = FileSystem.OpenAppPackageFileAsync("CommonPhrases.json").Result;
            using var reader = new StreamReader(stream);
            var json = reader.ReadToEnd();
            var phrases = JsonSerializer.Deserialize<List<Phrase>>(json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (phrases != null)
            {
                _db.Phrases.AddRange(phrases);
                _db.SaveChanges();
            }
        }
        catch { }
    }

    // Conversation CRUD
    public async Task<List<ConversationEntry>> GetConversationsAsync() =>
        await _db.Conversations.OrderByDescending(c => c.CreatedAt).ToListAsync();

    public async Task<List<ConversationEntry>> GetFavoritesAsync() =>
        await _db.Conversations.Where(c => c.IsFavorite).OrderByDescending(c => c.CreatedAt).ToListAsync();

    public async Task<ConversationEntry> SaveConversationAsync(ConversationEntry entry)
    {
        _db.Conversations.Add(entry);
        await _db.SaveChangesAsync();
        return entry;
    }

    public async Task DeleteConversationAsync(int id)
    {
        var entry = await _db.Conversations.FindAsync(id);
        if (entry != null)
        {
            if (!string.IsNullOrEmpty(entry.AudioCachePath) && File.Exists(entry.AudioCachePath))
                File.Delete(entry.AudioCachePath);
            _db.Conversations.Remove(entry);
            await _db.SaveChangesAsync();
        }
    }

    public async Task ToggleFavoriteAsync(int id)
    {
        var entry = await _db.Conversations.FindAsync(id);
        if (entry != null)
        {
            entry.IsFavorite = !entry.IsFavorite;
            await _db.SaveChangesAsync();
        }
    }

    public async Task UpdateConversationTranslationAsync(int id, string kannadaRomanized, string kannadaHindiScript)
    {
        var entry = await _db.Conversations.FindAsync(id);
        if (entry != null)
        {
            entry.KannadaRomanized = kannadaRomanized;
            entry.KannadaHindiScript = kannadaHindiScript;
            await _db.SaveChangesAsync();
        }
    }

    public async Task ClearAllConversationsAsync()
    {
        var all = await _db.Conversations.ToListAsync();
        foreach (var e in all)
        {
            if (!string.IsNullOrEmpty(e.AudioCachePath) && File.Exists(e.AudioCachePath))
                File.Delete(e.AudioCachePath);
        }
        _db.Conversations.RemoveRange(all);
        await _db.SaveChangesAsync();
    }

    // Phrases
    public async Task<List<Phrase>> GetPhrasesAsync(string? category = null)
    {
        var query = _db.Phrases.AsQueryable();
        if (!string.IsNullOrEmpty(category))
            query = query.Where(p => p.Category == category);
        return await query.ToListAsync();
    }

    public async Task<List<string>> GetPhraseCategoriesAsync() =>
        await _db.Phrases.Select(p => p.Category).Distinct().ToListAsync();

    public async Task TogglePhraseFavoriteAsync(int id)
    {
        var phrase = await _db.Phrases.FindAsync(id);
        if (phrase != null)
        {
            phrase.IsFavorite = !phrase.IsFavorite;
            await _db.SaveChangesAsync();
        }
    }

    public async Task<List<Phrase>> GetFavoritePhrasesAsync() =>
        await _db.Phrases.Where(p => p.IsFavorite).ToListAsync();
}
