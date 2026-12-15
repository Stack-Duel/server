using Ardalis.Result;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MediatR;
using Moq;
using StackDuel.Api.Controllers;
using StackDuel.Api.Requests.Audit;
using StackDuel.Application.Audit.Dtos;
using StackDuel.Application.Pagination;
using StackDuel.Application.Queries.Audit.GetAuditLogPageable;

namespace StackDuel.Api.Tests.Controllers;

public class AuditLogControllerTests
{
    [Fact]
    public async Task GetAuditLog_ReturnsTheServicesPage()
    {
        PageResult<AuditLogEntryDto> page = ControllerAssert.Page<AuditLogEntryDto>();
        Mock<IMediator> mediator = new();
        mediator
            .Setup(x => x.Send(It.IsAny<GetAuditLogPageableQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<PageResult<AuditLogEntryDto>>.Success(page));

        ActionResult<PageResult<AuditLogEntryDto>> result = await ControllerAssert
            .WithHttpContext(new AuditLogController(mediator.Object))
            .GetAuditLog(new GetAuditLogPageableRequest(1, 20, DateTime.UnixEpoch), CancellationToken.None);

        Assert.Equal(StatusCodes.Status200OK, ControllerAssert.StatusCodeOf(result));
        Assert.Same(page, ControllerAssert.ValueOf(result));
    }

    [Fact]
    public async Task GetAuditLog_ForwardsPageSizeAndTimestampFromTheQueryString()
    {
        DateTime timestamp = new(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc);
        Mock<IMediator> mediator = new();
        mediator
            .Setup(x => x.Send(It.IsAny<GetAuditLogPageableQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<PageResult<AuditLogEntryDto>>.Success(ControllerAssert.Page<AuditLogEntryDto>()));

        await ControllerAssert
            .WithHttpContext(new AuditLogController(mediator.Object))
            .GetAuditLog(new GetAuditLogPageableRequest(3, 50, timestamp), CancellationToken.None);

        mediator.Verify(
            x =>
                x.Send(
                    It.Is<GetAuditLogPageableQuery>(q =>
                        q.PaginationRequest.Page == 3
                        && q.PaginationRequest.Size == 50
                        && q.PaginationRequest.Timestamp == timestamp
                    ),
                    It.IsAny<CancellationToken>()
                ),
            Times.Once
        );
    }
}