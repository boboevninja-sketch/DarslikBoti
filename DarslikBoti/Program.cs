using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;

var BOT_TOKEN = "8928388299:AAH44JheBf5QczCWMDyO2XmQla-6d5X8Fs4";
var bot = new TelegramBotClient(BOT_TOKEN);

var userState = new Dictionary<long, string>();
var userProgress = new Dictionary<long, UserProgress>();

var courses = new List<Course>
{
    new Course
    {
        Id = 1,
        Title = ".NET Backend",
        Emoji = "💻",
        Description = "ASP.NET Core, EF Core, SQL, REST API",
        Modules =
        [
            new Module
            {
                Id = 1,
                Title = "Boshlanish",
                Lessons =
                [
                    new Lesson(1, "Kirish", "Darsga kirish", "https://www.youtube.com/watch?v=YbRe4iIVYJk", "docs/dotnet/1.pdf"),
                    new Lesson(2, "Variables", "O'zgaruvchilar", "https://www.youtube.com/watch?v=jVMbPUhfzdw", "docs/dotnet/2.pdf")
                ]
            },
            new Module
            {
                Id = 2,
                Title = "ASP.NET Core",
                Lessons =
                [
                    new Lesson(1, "Web API intro", "Web API kirish", "https://www.youtube.com/watch?v=UmrALvR_j-k", "docs/dotnet/3.pdf")
                ]
            }
        ]
    },
    new Course
    {
        Id = 2,
        Title = "Flutter",
        Emoji = "📱",
        Description = "Dart, Widgets, State Management",
        Modules =
        [
            new Module
            {
                Id = 1,
                Title = "Asoslar",
                Lessons =
                [
                    new Lesson(1, "Introduction", "Flutterga kirish", "https://www.youtube.com/watch?v=5bJR7M2L7K0", "docs/flutter/1.pdf"),
                    new Lesson(2, "Widgets", "Widgetlar", "https://www.youtube.com/watch?v=x0uinJvhNxI", "docs/flutter/2.pdf")
                ]
            }
        ]
    }
};

using var cts = new CancellationTokenSource();
bot.StartReceiving(
    HandleUpdateAsync,
    HandleErrorAsync,
    new ReceiverOptions { AllowedUpdates = Array.Empty<UpdateType>() },
    cts.Token
);

Console.WriteLine("Lesson bot started");
Console.ReadLine();
cts.Cancel();

async Task HandleUpdateAsync(ITelegramBotClient bot, Update update, CancellationToken ct)
{
if (update.Message is { } msg)
await HandleMessage(msg, ct);
else if (update.CallbackQuery is { } cb)
await HandleCallback(cb, ct);
}

async Task HandleMessage(Message msg, CancellationToken ct)
{
var chatId = msg.Chat.Id;
var text = msg.Text ?? "";

if (text == "/start")
{
var kb = new InlineKeyboardMarkup(new[]
{
            new[] { InlineKeyboardButton.WithCallbackData("📚 Kurslar", "courses") },
            new[] { InlineKeyboardButton.WithCallbackData("🔎 Qidiruv", "search") },
            new[] { InlineKeyboardButton.WithCallbackData("▶ Continue learning", "continue") }
        });

await bot.SendMessage(
    chatId,
    "🎓 Smart Lesson Bot\n\nKurslar, real video darslar va PDF materiallar uchun tayyor.",
    replyMarkup: kb,
    cancellationToken: ct);
return;
}

if (userState.TryGetValue(chatId, out var state) && state == "search_wait")
{
await SearchLessons(chatId, text, ct);
userState.Remove(chatId);
return;
}
}

async Task HandleCallback(CallbackQuery cb, CancellationToken ct)
{
var chatId = cb.Message!.Chat.Id;
var data = cb.Data ?? "";

await bot.AnswerCallbackQuery(cb.Id, cancellationToken: ct);

if (data == "courses")
{
await ShowCourses(chatId, ct);
return;
}

if (data == "search")
{
userState[chatId] = "search_wait";
await bot.SendMessage(chatId, "🔎 Kurs yoki dars nomini yozing:", cancellationToken: ct);
return;
}

if (data == "continue")
{
if (userProgress.TryGetValue(chatId, out var progress) && progress.LastCourseId > 0)
await ShowLesson(chatId, progress.LastCourseId, progress.LastModuleId, progress.LastLessonId, ct);
else
await bot.SendMessage(chatId, "Hali progress yo'q.", cancellationToken: ct);
return;
}

if (data.StartsWith("course:"))
{
var courseId = int.Parse(data[7..]);
await ShowModules(chatId, courseId, ct);
return;
}

if (data.StartsWith("module:"))
{
var parts = data.Split(':');
await ShowLessons(chatId, int.Parse(parts[1]), int.Parse(parts[2]), ct);
return;
}

if (data.StartsWith("lesson:"))
{
var parts = data.Split(':');
await ShowLesson(chatId, int.Parse(parts[1]), int.Parse(parts[2]), int.Parse(parts[3]), ct);
return;
}

if (data.StartsWith("done:"))
{
var parts = data.Split(':');
var courseId = int.Parse(parts[1]);
var moduleId = int.Parse(parts[2]);
var lessonId = int.Parse(parts[3]);

userProgress[chatId] = new UserProgress
{
LastCourseId = courseId,
LastModuleId = moduleId,
LastLessonId = lessonId,
CompletedLessons = userProgress.TryGetValue(chatId, out var p) ? p.CompletedLessons + 1 : 1
};

await bot.SendMessage(chatId, "✅ Dars bajarildi deb belgilandi.", cancellationToken: ct);
}
}

async Task ShowCourses(long chatId, CancellationToken ct)
{
var rows = courses.Select(c => new[] { InlineKeyboardButton.WithCallbackData($"{c.Emoji} {c.Title}", $"course:{c.Id}") }).ToArray();
await bot.SendMessage(chatId, "📚 Kurslar:", replyMarkup: new InlineKeyboardMarkup(rows), cancellationToken: ct);
}

async Task ShowModules(long chatId, int courseId, CancellationToken ct)
{
var course = courses.FirstOrDefault(c => c.Id == courseId);
if (course == null) return;

var rows = course.Modules.Select(m => new[] { InlineKeyboardButton.WithCallbackData($"📦 {m.Title}", $"module:{courseId}:{m.Id}") }).ToArray();

await bot.SendMessage(
    chatId,
    $"📘 {course.Emoji} {course.Title}\n{course.Description}",
    replyMarkup: new InlineKeyboardMarkup(rows),
    cancellationToken: ct);
}

async Task ShowLessons(long chatId, int courseId, int moduleId, CancellationToken ct)
{
var course = courses.FirstOrDefault(c => c.Id == courseId);
var module = course?.Modules.FirstOrDefault(m => m.Id == moduleId);
if (course == null || module == null) return;

var rows = module.Lessons.Select(l => new[] { InlineKeyboardButton.WithCallbackData($"🎬 {l.Title}", $"lesson:{courseId}:{moduleId}:{l.Id}") }).ToArray();

await bot.SendMessage(
    chatId,
    $"📦 {module.Title}",
    replyMarkup: new InlineKeyboardMarkup(rows),
    cancellationToken: ct);
}

async Task ShowLesson(long chatId, int courseId, int moduleId, int lessonId, CancellationToken ct)
{
var course = courses.FirstOrDefault(c => c.Id == courseId);
var module = course?.Modules.FirstOrDefault(m => m.Id == moduleId);
var lesson = module?.Lessons.FirstOrDefault(l => l.Id == lessonId);
if (course == null || module == null || lesson == null) return;

var kb = new InlineKeyboardMarkup(new[]
{
        new[] { InlineKeyboardButton.WithUrl("▶ Video darsni ochish", lesson.VideoUrl) },
        new[] { InlineKeyboardButton.WithCallbackData("✅ Mark as done", $"done:{courseId}:{moduleId}:{lessonId}") }
    });

var text =
    $"🎬 *{lesson.Title}*\n\n" +
    $"📌 {lesson.Topic}\n\n" +
    $"💡 Video internetdan ochiladi, PDF esa alohida material sifatida ishlatiladi.";

await bot.SendMessage(chatId, text, parseMode: ParseMode.Markdown, replyMarkup: kb, cancellationToken: ct);
}

async Task SearchLessons(long chatId, string query, CancellationToken ct)
{
var found = courses
    .SelectMany(c => c.Modules.SelectMany(m => m.Lessons.Select(l => new { Course = c, Module = m, Lesson = l })))
    .Where(x =>
        x.Course.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ||
        x.Module.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ||
        x.Lesson.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ||
        x.Lesson.Topic.Contains(query, StringComparison.OrdinalIgnoreCase))
    .Take(10)
    .ToList();

if (!found.Any())
{
await bot.SendMessage(chatId, "Natija topilmadi.", cancellationToken: ct);
return;
}

var text = string.Join("\n\n", found.Select(x => $"📘 {x.Course.Title}\n📦 {x.Module.Title}\n🎬 {x.Lesson.Title}"));
await bot.SendMessage(chatId, text, cancellationToken: ct);
}

Task HandleErrorAsync(ITelegramBotClient bot, Exception ex, HandleErrorSource source, CancellationToken ct)
{
Console.WriteLine(ex.ToString());
return Task.CompletedTask;
}

class Course
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string Emoji { get; set; } = "";
    public List<Module> Modules { get; set; } = [];
}

class Module
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public List<Lesson> Lessons { get; set; } = [];
}

class Lesson
{
    public int Id { get; }
    public string Title { get; }
    public string Topic { get; }
    public string VideoUrl { get; }
    public string PdfPath { get; }

    public Lesson(int id, string title, string topic, string videoUrl, string pdfPath)
    {
        Id = id;
        Title = title;
        Topic = topic;
        VideoUrl = videoUrl;
        PdfPath = pdfPath;
    }
}

class UserProgress
{
    public int LastCourseId { get; set; }
    public int LastModuleId { get; set; }
    public int LastLessonId { get; set; }
    public int CompletedLessons { get; set; }
}