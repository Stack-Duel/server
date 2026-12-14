namespace StackDuel.Application.Messaging;

public interface IIdempotentMessage
{
    string IdempotencyKey { get; }
}
