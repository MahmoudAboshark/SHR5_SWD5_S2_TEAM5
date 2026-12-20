using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using TaskFlow.Controllers;
using TaskFlow.Models;
using TaskFlow.Services;
using Xunit;
using static TaskFlow.Tests.TestSupport;

namespace TaskFlow.Tests
{
    // v5.3.4: inviting someone who already has an account must work
    public class InviteExistingUserTests
    {
        private sealed class CapturingEmail : IAppEmailSender
        {
            public List<(string To, string Body)> Sent { get; } = new();
            public Task SendAsync(string to, string subject, string body) { Sent.Add((to, body)); return Task.CompletedTask; }
        }

        private static async Task<(TaskFlow.Data.AppDbContext Ctx, User Leader, User Existing, Teamwork Team, InviteService Svc, CapturingEmail Mail)> SetupAsync()
        {
            var ctx = CreateContext();
            var leader = await AddUserAsync(ctx, "Leader", "leader@gmail.com");
            var existing = await AddUserAsync(ctx, "Already Here", "here@gmail.com");
            var team = new Teamwork { Name = "Design Crew", CreatedByUserId = leader.Id };
            ctx.Teamworks.Add(team);
            ctx.TeamworkMembers.Add(new TeamworkMember { Teamwork = team, UserId = leader.Id, Role = UserRoles.Leader });
            await ctx.SaveChangesAsync();
            var mail = new CapturingEmail();
            return (ctx, leader, existing, team, new InviteService(ctx, new PasswordHasher<User>(), mail), mail);
        }

        [Fact]
        public async Task Invite_ToAnExistingAccount_SendsTheEmail_AndTheUserJoinsOnAccept()
        {
            var (ctx, leader, existing, team, svc, mail) = await SetupAsync();
            string? token = null;

            await svc.CreateAsync(leader, team, "Here@Gmail.com", t => { token = t; return "/Invites/Accept?token=" + t; });

            var sent = Assert.Single(mail.Sent);
            Assert.Equal("here@gmail.com", sent.To);
            Assert.Contains("already have an account", sent.Body);
            Assert.True(await svc.HasAccountAsync("here@gmail.com"));

            var joined = await svc.JoinExistingAsync(token!, existing.Id);

            Assert.Equal(team.Id, joined.Id);
            var m = Assert.Single(ctx.TeamworkMembers.Where(x => x.UserId == existing.Id));
            Assert.Equal(UserRoles.Member, m.Role);
            // the invite is used up
            Assert.Null(await svc.FindValidAsync(token!));
        }

        [Fact]
        public async Task Invite_ToSomeoneAlreadyInTheTeam_IsRejected()
        {
            var (ctx, leader, existing, team, svc, mail) = await SetupAsync();
            ctx.TeamworkMembers.Add(new TeamworkMember { TeamworkId = team.Id, UserId = existing.Id, Role = UserRoles.Member });
            await ctx.SaveChangesAsync();

            await Assert.ThrowsAsync<BusinessRuleException>(() =>
                svc.CreateAsync(leader, team, "here@gmail.com", t => "/x/" + t));
            Assert.Empty(mail.Sent);
        }

        [Fact]
        public async Task JoinExisting_WithAnotherSignedInAccount_IsRejected()
        {
            var (ctx, leader, _, team, svc, _) = await SetupAsync();
            var stranger = await AddUserAsync(ctx, "Stranger", "stranger@gmail.com");
            string? token = null;
            await svc.CreateAsync(leader, team, "here@gmail.com", t => { token = t; return "/x/" + t; });

            await Assert.ThrowsAsync<BusinessRuleException>(() => svc.JoinExistingAsync(token!, stranger.Id));
            Assert.Empty(ctx.TeamworkMembers.Where(m => m.UserId == stranger.Id));
        }

        [Fact]
        public async Task AcceptPage_ForAnExistingAccount_AsksToSignIn_ThenOffersJoin()
        {
            var (ctx, leader, existing, team, svc, _) = await SetupAsync();
            string? token = null;
            await svc.CreateAsync(leader, team, "here@gmail.com", t => { token = t; return "/x/" + t; });

            var anon = new InvitesController(svc).WithUser(null);
            anon.Url = new FakeUrlHelper();
            var redirect = Assert.IsType<RedirectToActionResult>(await anon.Accept(token));
            Assert.Equal("Login", redirect.ActionName);

            var signedIn = new InvitesController(svc).WithUser(existing.Id);
            signedIn.Url = new FakeUrlHelper();
            signedIn.ControllerContext.HttpContext.User = new System.Security.Claims.ClaimsPrincipal(
                new System.Security.Claims.ClaimsIdentity(new[]
                {
                    new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.NameIdentifier, existing.Id.ToString())
                }, "TestAuth"));
            var view = Assert.IsType<ViewResult>(await signedIn.Accept(token));
            var model = Assert.IsType<TaskFlow.ViewModels.InviteAcceptViewModel>(view.Model);
            Assert.True(model.ExistingAccount);
            Assert.Equal("Design Crew", model.TeamName);

            var result = await signedIn.JoinExisting(token);
            Assert.IsType<RedirectToActionResult>(result);
            Assert.Single(ctx.TeamworkMembers.Where(m => m.UserId == existing.Id));
        }
    }
}
