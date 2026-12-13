using Ardalis.Result;
using FluentValidation;
using StackDuel.Application.Events;
using StackDuel.Domain.Feedback;
using StackDuel.Domain.Feedback.Entities;
using StackDuel.Domain.Feedback.Factories;
using StackDuel.Domain.Feedback.ValueObjects;
using StackDuel.Domain.SeedWork;

namespace StackDuel.Application.Commands.Feedback.SubmitFeedback;

internal sealed class SubmitFeedbackHandler(
    IAggregateFactory<FeedbackSubmission, CreateFeedbackSubmissionParams> feedbackFactory,
    IFeedbackWriteRepository feedbackRepository,
    IDomainEventDispatcher domainEventDispatcher
) : ICommandHandler<SubmitFeedbackCommand, Guid>
{
    public async Task<Result<Guid>> Handle(
        SubmitFeedbackCommand request,
        CancellationToken cancellationToken
    )
    {
        var feedback = feedbackFactory.Create(
            new CreateFeedbackSubmissionParams(
                request.UserId,
                request.Type,
                new FeedbackMessage(request.Message),
                request.Rating is int rating ? new FeedbackRating(rating) : null,
                request.ContextType,
                request.ContextEntityId,
                request.PageUrl,
                request.UserAgent
            )
        );

        await feedbackRepository.AddAsync(feedback, cancellationToken);
        await domainEventDispatcher.DispatchAsync(feedback.PopDomainEvents(), cancellationToken);

        return Result<Guid>.Success(feedback.Id);
    }
}