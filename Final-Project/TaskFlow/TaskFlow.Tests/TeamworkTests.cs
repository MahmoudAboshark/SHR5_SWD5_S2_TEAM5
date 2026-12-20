using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;
using TaskFlow.Controllers;
using TaskFlow.Data;
using TaskFlow.Models;
using TaskFlow.Services;
using Xunit;
using static TaskFlow.Tests.TestSupport;

namespace TaskFlow.Tests
{
    // Teamworks: the creator leads, members join by invite, and only Leaders can invite.
    public class TeamworkTests
    {
        private sealed class NoopEmailSender : IAppEmailSender
        {
            public Task SendAsync(string to, string subject, string body) => Task.CompletedTask;
        }

        private static async Task<(AppDbContext Ctx, User Leader, Teamwork Teamwork)> SetupAsync()
        {
            var ctx = CreateContext();
            var service = new TeamworkService(ctx);
            var leader = await AddUserAsync(ctx, "Leader", "leader@gmail.com");
            var teamwork = await service.CreateAsync(leader.Id, "Website Team");
            return (ctx, leader, teamwork);
        }

        [Fact]
        public async Task Create_MakesTheCreatorTheLeader()
        {
            var (ctx, leader, teamwork) = await SetupAsync();

            var membership = Assert.Single(await ctx.TeamworkMembers.ToListAsync());
            Assert.Equal(leader.Id, membership.UserId);
            Assert.Equal(UserRoles.Leader, membership.Role);
            Assert.True(await new TeamworkService(ctx).IsLeaderAsync(teamwork.Id, leader.Id));
        }

        [Fact]
        public async Task Create_RejectsBlankName()
        {
            var ctx = CreateContext();
            var service = new TeamworkService(ctx);
            var leader = await AddUserAsync(ctx, "Leader", "leader@gmail.com");

            await Assert.ThrowsAsync<BusinessRuleException>(() => service.CreateAsync(leader.Id, "  "));
        }

        [Fact]
        public async Task Invite_ByLeader_LinksTheInviteToTheTeamwork_AndAcceptAddsTheMember()
        {
            var (ctx, leader, teamwork) = await SetupAsync();
            var invites = new InviteService(ctx, new PasswordHasher<User>(), new NoopEmailSender());

            string? token = null;
            await invites.CreateAsync(leader, teamwork, "newbie@gmail.com", t =>
            {
                token = t;
                return "/accept/" + t;
            });

            var invite = Assert.Single(ctx.Invites);
            Assert.Equal(teamwork.Id, invite.TeamworkId);

            var user = await invites.AcceptAsync(token!, "New Member", "secret123");

            Assert.Equal(UserRoles.Member, user.Role);
            var membership = Assert.Single(ctx.TeamworkMembers.Where(m => m.UserId == user.Id));
            Assert.Equal(teamwork.Id, membership.TeamworkId);
            Assert.Equal(UserRoles.Member, membership.Role);
        }

        [Fact]
        public async Task Invite_ByNonLeader_IsRejected()
        {
            var (ctx, leader, teamwork) = await SetupAsync();
            var member = await AddUserAsync(ctx, "Member", "member@gmail.com");
            ctx.TeamworkMembers.Add(new TeamworkMember { TeamworkId = teamwork.Id, UserId = member.Id, Role = UserRoles.Member });
            await ctx.SaveChangesAsync();

            var controller = new TeamworkController(
                new TeamworkService(ctx),
                new InviteService(ctx, new PasswordHasher<User>(), new NoopEmailSender()),
                new TeamMemberService(ctx),
                new AttendanceService(ctx)).WithUser(member.Id);

            var result = await controller.Invite(teamwork.Id, "newbie@gmail.com");

            Assert.IsType<RedirectToActionResult>(result);
            Assert.True(controller.TempData.ContainsKey("ErrorMessage"));
            Assert.Empty(ctx.Invites);
        }

        [Fact]
        public async Task Details_NonMember_CannotOpenTheTeamwork()
        {
            var (ctx, _, teamwork) = await SetupAsync();
            var outsider = await AddUserAsync(ctx, "Outsider", "outsider@gmail.com");

            var controller = new TeamworkController(
                new TeamworkService(ctx),
                new InviteService(ctx, new PasswordHasher<User>(), new NoopEmailSender()),
                new TeamMemberService(ctx),
                new AttendanceService(ctx)).WithUser(outsider.Id);

            var result = await controller.Details(teamwork.Id);

            Assert.IsType<ForbidResult>(result);
        }
    }
}
