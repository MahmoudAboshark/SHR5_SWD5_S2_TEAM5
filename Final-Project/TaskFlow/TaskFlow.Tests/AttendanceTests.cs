using Microsoft.EntityFrameworkCore;
using TaskFlow.Data;
using TaskFlow.Models;
using TaskFlow.Services;
using Xunit;
using static TaskFlow.Tests.TestSupport;

namespace TaskFlow.Tests
{
    // Attendance by QR code, scoped to a Teamwork: the Teamwork's Leaders open sessions,
    // its Members check in, everyone else is rejected.
    public class AttendanceTests
    {
        private static async Task<(AppDbContext Ctx, User Leader, User Member, Teamwork Teamwork)> SetupAsync()
        {
            var ctx = CreateContext();

            var leader = new User { FullName = "Leader One", Email = "leader@gmail.com", PasswordHash = "x" };
            var member = new User { FullName = "Member One", Email = "member@gmail.com", PasswordHash = "x" };
            ctx.Users.AddRange(leader, member);
            await ctx.SaveChangesAsync();

            var teamwork = new Teamwork { Name = "Team", CreatedByUserId = leader.Id };
            ctx.Teamworks.Add(teamwork);
            ctx.TeamworkMembers.Add(new TeamworkMember { Teamwork = teamwork, UserId = leader.Id, Role = UserRoles.Leader });
            ctx.TeamworkMembers.Add(new TeamworkMember { Teamwork = teamwork, UserId = member.Id, Role = UserRoles.Member });
            await ctx.SaveChangesAsync();

            return (ctx, leader, member, teamwork);
        }

        [Fact]
        public async Task Create_StoresSession_WithToken_Teamwork_AndDefaultDuration()
        {
            var (ctx, leader, _, teamwork) = await SetupAsync();
            var service = new AttendanceService(ctx);

            var session = await service.CreateAsync(teamwork.Id, leader.Id, "  Lecture 1  ", DateTime.Now, AttendanceService.DefaultDurationMinutes);

            Assert.True(session.Id > 0);
            Assert.Equal("Lecture 1", session.Title);
            Assert.Equal(teamwork.Id, session.TeamworkId);
            Assert.False(string.IsNullOrWhiteSpace(session.Token));
            Assert.Equal(15, session.DurationMinutes);
        }

        [Fact]
        public async Task Create_RejectsEmptyTitle_AndBadDuration()
        {
            var (ctx, leader, _, teamwork) = await SetupAsync();
            var service = new AttendanceService(ctx);

            await Assert.ThrowsAsync<BusinessRuleException>(
                () => service.CreateAsync(teamwork.Id, leader.Id, "   ", DateTime.Now, 15));
            await Assert.ThrowsAsync<BusinessRuleException>(
                () => service.CreateAsync(teamwork.Id, leader.Id, "Session", DateTime.Now, 0));
            await Assert.ThrowsAsync<BusinessRuleException>(
                () => service.CreateAsync(teamwork.Id, leader.Id, "Session", DateTime.Now, 481));
        }

        [Fact]
        public async Task Create_NonLeaderMember_IsRejected()
        {
            var (ctx, _, member, teamwork) = await SetupAsync();
            var service = new AttendanceService(ctx);

            await Assert.ThrowsAsync<BusinessRuleException>(
                () => service.CreateAsync(teamwork.Id, member.Id, "Lecture", DateTime.Now, 15));
            Assert.Empty(await ctx.AttendanceSessions.ToListAsync());
        }

        [Fact]
        public async Task CheckIn_RecordsOneRow_AndASecondScanSaysAlreadyRecorded()
        {
            var (ctx, leader, member, teamwork) = await SetupAsync();
            var service = new AttendanceService(ctx);
            var session = await service.CreateAsync(teamwork.Id, leader.Id, "Lecture", DateTime.Now, 15);

            var first = await service.CheckInAsync(session.Token, member.Id);
            var second = await service.CheckInAsync(session.Token, member.Id);

            Assert.Equal(CheckInStatus.Recorded, first.Status);
            Assert.Equal(CheckInStatus.AlreadyRecorded, second.Status);
            Assert.Single(await ctx.AttendanceRecords.ToListAsync());
        }

        [Fact]
        public async Task CheckIn_UnknownToken_IsRejected()
        {
            var (ctx, _, member, _) = await SetupAsync();
            var service = new AttendanceService(ctx);

            var result = await service.CheckInAsync("not-a-real-token", member.Id);

            Assert.Equal(CheckInStatus.UnknownToken, result.Status);
        }

        [Fact]
        public async Task CheckIn_ExpiredSession_IsRejected()
        {
            var (ctx, leader, member, teamwork) = await SetupAsync();
            var service = new AttendanceService(ctx);
            var session = await service.CreateAsync(teamwork.Id, leader.Id, "Old lecture", DateTime.Now.AddMinutes(-30), 15);

            var result = await service.CheckInAsync(session.Token, member.Id);

            Assert.Equal(CheckInStatus.Expired, result.Status);
        }

        [Fact]
        public async Task CheckIn_ClosedSession_IsRejected()
        {
            var (ctx, leader, member, teamwork) = await SetupAsync();
            var service = new AttendanceService(ctx);
            var session = await service.CreateAsync(teamwork.Id, leader.Id, "Lecture", DateTime.Now, 60);

            Assert.True(await service.CloseAsync(session.Id, leader.Id));

            var result = await service.CheckInAsync(session.Token, member.Id);

            Assert.Equal(CheckInStatus.Closed, result.Status);
        }

        [Fact]
        public async Task CheckIn_UserOutsideTheTeamwork_IsRejected()
        {
            var (ctx, leader, _, teamwork) = await SetupAsync();
            var outsider = await AddUserAsync(ctx, "Outsider", "outsider@gmail.com");
            var service = new AttendanceService(ctx);
            var session = await service.CreateAsync(teamwork.Id, leader.Id, "Lecture", DateTime.Now, 15);

            var result = await service.CheckInAsync(session.Token, outsider.Id);

            Assert.Equal(CheckInStatus.NotInTeam, result.Status);
        }

        [Fact]
        public async Task Close_OnlyWorks_ForATeamworkLeader()
        {
            var (ctx, leader, member, teamwork) = await SetupAsync();
            var service = new AttendanceService(ctx);
            var session = await service.CreateAsync(teamwork.Id, leader.Id, "Lecture", DateTime.Now, 60);

            Assert.False(await service.CloseAsync(session.Id, member.Id));
            Assert.Null((await ctx.AttendanceSessions.FindAsync(session.Id))!.ClosedAt);

            Assert.True(await service.CloseAsync(session.Id, leader.Id));
            Assert.NotNull((await ctx.AttendanceSessions.FindAsync(session.Id))!.ClosedAt);
        }

        [Fact]
        public async Task History_ReturnsOnlyTheMembersOwnRecords()
        {
            var (ctx, leader, member, teamwork) = await SetupAsync();
            var other = await AddUserAsync(ctx, "Other Member", "other@gmail.com");
            ctx.TeamworkMembers.Add(new TeamworkMember { TeamworkId = teamwork.Id, UserId = other.Id, Role = UserRoles.Member });
            await ctx.SaveChangesAsync();

            var service = new AttendanceService(ctx);
            var session = await service.CreateAsync(teamwork.Id, leader.Id, "Lecture", DateTime.Now, 15);
            await service.CheckInAsync(session.Token, member.Id);
            await service.CheckInAsync(session.Token, other.Id);

            var history = await service.GetHistoryForUserAsync(member.Id);

            var record = Assert.Single(history);
            Assert.Equal(member.Id, record.UserId);
            Assert.Equal("Lecture", record.AttendanceSession.Title);
        }

        [Fact]
        public async Task Csv_ListsAttendedAndMissingTeamworkMembers()
        {
            var (ctx, leader, member, teamwork) = await SetupAsync();
            var absent = await AddUserAsync(ctx, "Absent Member", "absent@gmail.com");
            ctx.TeamworkMembers.Add(new TeamworkMember { TeamworkId = teamwork.Id, UserId = absent.Id, Role = UserRoles.Member });
            await ctx.SaveChangesAsync();

            var service = new AttendanceService(ctx);
            var session = await service.CreateAsync(teamwork.Id, leader.Id, "Lecture", DateTime.Now, 15);
            await service.CheckInAsync(session.Token, member.Id);

            var csv = await service.BuildCsvAsync(session.Id);

            Assert.Contains("Attended", csv);
            Assert.Contains("member@gmail.com", csv);
            Assert.Contains("Missing", csv);
            Assert.Contains("absent@gmail.com", csv);
        }

        [Fact]
        public async Task Create_WithDays_MakesOneSessionPerDay_EachWithItsOwnToken()
        {
            var (ctx, leader, _, teamwork) = await SetupAsync();
            var service = new AttendanceService(ctx);
            var start = DateTime.Today.AddHours(9);

            await service.CreateAsync(teamwork.Id, leader.Id, "Sprint", start, 30, days: 15);

            var sessions = await ctx.AttendanceSessions.OrderBy(x => x.StartsAt).ToListAsync();
            Assert.Equal(15, sessions.Count);
            Assert.Equal(15, sessions.Select(x => x.Token).Distinct().Count());
            Assert.Single(sessions.Select(x => x.SeriesId).Distinct());
            Assert.NotNull(sessions[0].SeriesId);
            Assert.Equal(start.AddDays(14), sessions[14].StartsAt);
            Assert.Equal("Sprint (15/15)", sessions[14].Title);
        }

        [Fact]
        public async Task Create_DaysOutOfRange_IsRejected()
        {
            var (ctx, leader, _, teamwork) = await SetupAsync();
            var service = new AttendanceService(ctx);

            await Assert.ThrowsAsync<BusinessRuleException>(() => service.CreateAsync(teamwork.Id, leader.Id, "X", DateTime.Now, 15, days: 0));
            await Assert.ThrowsAsync<BusinessRuleException>(() => service.CreateAsync(teamwork.Id, leader.Id, "X", DateTime.Now, 15, days: 61));
        }

        [Fact]
        public async Task SendDueReminders_NotifiesEveryTeamMemberOnce_AndOnlyForStartedOpenSessions()
        {
            var (ctx, leader, member, teamwork) = await SetupAsync();
            var service = new AttendanceService(ctx);
            // day 1 started a minute ago (open), day 2 is tomorrow (not started)
            await service.CreateAsync(teamwork.Id, leader.Id, "Daily", DateTime.Now.AddMinutes(-1), 30, days: 2);

            Assert.Equal(2, await service.SendDueRemindersAsync());
            Assert.Equal(0, await service.SendDueRemindersAsync()); // already sent

            var notes = await ctx.Notifications.ToListAsync();
            Assert.Equal(2, notes.Count);
            Assert.All(notes, n => Assert.Equal("Notif.AttendanceOpen", n.MessageKey));
            Assert.Contains(notes, n => n.UserId == member.Id);
        }

        [Fact]
        public async Task SendDueReminders_SkipsClosedAndExpiredSessions()
        {
            var (ctx, leader, _, teamwork) = await SetupAsync();
            var service = new AttendanceService(ctx);
            var closed = await service.CreateAsync(teamwork.Id, leader.Id, "Closed", DateTime.Now.AddMinutes(-1), 30);
            await service.CloseAsync(closed.Id, leader.Id);
            await service.CreateAsync(teamwork.Id, leader.Id, "Expired", DateTime.Now.AddHours(-3), 10);

            Assert.Equal(0, await service.SendDueRemindersAsync());
            Assert.Empty(await ctx.Notifications.ToListAsync());
        }

        [Fact]
        public async Task GetTasksForDay_ReturnsMyOpenTasksDueByThatDay_NotOthersOrCompleted()
        {
            var (ctx, leader, member, _) = await SetupAsync();
            var project = await AddProjectAsync(ctx, ownerId: leader.Id);
            var due = await AddTaskAsync(ctx, project.Id, TaskStatusEnum.ToDo, dueInDays: 0, assignedTo: member.Id);
            await AddTaskAsync(ctx, project.Id, TaskStatusEnum.Completed, dueInDays: 0, assignedTo: member.Id);
            await AddTaskAsync(ctx, project.Id, TaskStatusEnum.ToDo, dueInDays: 9, assignedTo: member.Id);
            await AddTaskAsync(ctx, project.Id, TaskStatusEnum.ToDo, dueInDays: 0, assignedTo: leader.Id);
            var service = new AttendanceService(ctx);

            var tasks = await service.GetTasksForDayAsync(member.Id, DateTime.Now);

            Assert.Equal(due.Id, Assert.Single(tasks).Id);
        }

        [Fact]
        public async Task SeriesCsv_HasOneRowPerMemberPerDay()
        {
            var (ctx, leader, member, teamwork) = await SetupAsync();
            var service = new AttendanceService(ctx);
            var first = await service.CreateAsync(teamwork.Id, leader.Id, "Daily", DateTime.Now.AddMinutes(-1), 30, days: 3);
            await service.CheckInAsync(first.Token, member.Id);

            var csv = await service.BuildSeriesCsvAsync(first.Id);
            var lines = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries);

            Assert.Equal(1 + 3 * 2, lines.Length); // header + 3 days x 2 members
            Assert.Equal(1, lines.Count(l => l.Contains("member@gmail.com") && l.Contains("Attended")));
            Assert.Equal(2, lines.Count(l => l.Contains("member@gmail.com") && l.Contains("Missing")));
        }
    }
}
