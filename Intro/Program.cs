using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Rewrite;

var builder = WebApplication.CreateBuilder(args);

// Register services
// Singleton: lives as long as the application is running, doesn't make a new instance
builder.Services.AddSingleton<ITaskService>(new inMemoryTaskService());

var app = builder.Build();

// Order matters!
app.UseRewriter(new RewriteOptions().AddRedirect("tasks/(.*)", "todos/$1"));
// Custom middleware
app.Use(async (context, next) =>
{
  Console.WriteLine($"[{context.Request.Method} {context.Request.Path} {DateTime.Now}] Started.");
  await next(context);
  Console.WriteLine($"[{context.Request.Method} {context.Request.Path} {DateTime.Now}] Finished.");
});

var todos = new List<Todo>();

app.MapGet("/todos", (ITaskService service) => service.GetTodos());

app.MapGet("/todos/{id}", Results<Ok<Todo>, NotFound> (int id, ITaskService service) =>
{
  var targetTodo = service.GetTodoById(id);
  return targetTodo is null
    ? TypedResults.NotFound()
    : TypedResults.Ok(targetTodo);
});

app.MapPost("/todos", (Todo task, ITaskService service) =>
{
  service.AddTodo(task);
  return TypedResults.Created("/todos/{id}", task);
})
.AddEndpointFilter(async (context, next) =>
{
  var taskArgument = context.GetArgument<Todo>(0);
  var errors = new Dictionary<string, string[]>();
  if (taskArgument.DueDate < DateTime.Now)
  {
    errors.Add(nameof(Todo.DueDate), ["Cannot have due date in the past"]);
  }
  if (taskArgument.isCompleted)
  {
    errors.Add(nameof(Todo.isCompleted), ["Cannot add completed todo"]);
  }
  if (errors.Count > 0)
  {
    return Results.ValidationProblem(errors);
  }

  return await next(context);
});

app.MapDelete("/todos/{id}", (int id, ITaskService service) =>
{
  service.DeleteTodoById(id);
  return TypedResults.NoContent();
});

app.Run();

public record Todo(int Id, string Name, DateTime DueDate, bool isCompleted);

interface ITaskService
{
  Todo? GetTodoById(int id);
  List<Todo> GetTodos();
  void DeleteTodoById(int id);
  Todo AddTodo(Todo task);
}

class inMemoryTaskService : ITaskService
{
  private readonly List<Todo> _todos = [];

  public Todo AddTodo(Todo task)
  {
    _todos.Add(task);
    return task;
  }

  public void DeleteTodoById(int id)
  {
    _todos.RemoveAll(task => id == task.Id);
  }

  public Todo? GetTodoById(int id)
  {
    return _todos.SingleOrDefault(t => id == t.Id);
  }

  public List<Todo> GetTodos()
  {
    return _todos;
  }
}