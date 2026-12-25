using api.Dtos.Tournament;
using api.Mappers;
using api.Models.Enums;
using api.Repository.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using TournamentBackEnd.Dtos.Tournament;
using TournamentBackEnd.Models.Node;
using TournamentBackEnd.Models.Tournament;

namespace TournamentBackEnd.Controllers;

[Route("api/tournament")]
[ApiController]
public class TournamentController : Controller
{
    private readonly ITournamentRepository _tournamentRepository;

    public TournamentController(ITournamentRepository tournamentRepository)
    {
        _tournamentRepository = tournamentRepository;
    }

    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        List<Tournament?> tournaments = await _tournamentRepository.GetAllTournamentsAsync();
        return Ok(tournaments);
    }

    [AllowAnonymous]
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById([FromRoute] int id)
    {
        var tournament = await _tournamentRepository.GetTournamentByIdAsync(id);
        if (tournament == null) return NotFound();
        return Ok(tournament);
    }

    [HttpPost]
    public async Task<IActionResult> CreateTournament([FromBody] CreateTournamentDto tournamentDto)
    {
        if (tournamentDto.TournamentType == TournamentType.SingleElimination && tournamentDto.Capacity % 2 != 0)
            return BadRequest("Single elimination needs an even number of teams");

        var tournament = tournamentDto.ToTournamentFromCreateDto();
        await _tournamentRepository.CreateTournamentAsync(tournament);
        return Ok();
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> UpdateTournament([FromRoute] int id, [FromBody] UpdateTournamentDto tournamentDto)
    {
        var tournament = await _tournamentRepository.GetTournamentByIdAsync(id);
        if (tournament == null) return NotFound();

        if (tournament.TournamentType != tournamentDto.TournamentType)
            return BadRequest("The type cannot be changed, the matches are already created");

        tournament.Title = tournamentDto.Title;
        tournament.Description = tournamentDto.Description ?? "";
        tournament.StartDate = tournamentDto.StartDate;
        tournament.EndDate = tournamentDto.EndDate;

        await _tournamentRepository.UpdateTournamentAsync(tournament);
        return Ok(tournament);
    }

    [HttpPut("/team/{id:int}")]
    public async Task<IActionResult> AddTeamToTournament([FromRoute] int id,
        [FromBody] AddTeamToTournamentDto tournamentDto)
    {
        var tournament = await _tournamentRepository.GetTournamentByIdAsync(id);
        if (tournament == null) return NotFound();
        var team = await _tournamentRepository.GetTeamByIdAsync(tournamentDto.TeamId, tournamentDto.TeamName);
        if (team == null) return NotFound();

        foreach (var node in tournament.TournamentNodes)
            if (node.Teams.Exists(t => t.Name == team.Name))
                return Conflict("Duplicate found");
        var nodes = FindNodesForNewTeam(tournament);
        if (nodes.IsNullOrEmpty()) return Conflict("Full tournament");
        foreach (var node in nodes)
        {
            node.Teams.Add(team);
            await _tournamentRepository.UpdateTournamentNodeAsync(node);
        }

        return Ok(nodes.First());
    }

    private static List<TournamentNode> FindNodesForNewTeam(Tournament tournament)
    {
        if (tournament.TournamentType != TournamentType.RoundRobin)
            return tournament.TournamentNodes
                .Where(x => x.Successors.Count == 0 && x.Teams.Count < 2)
                .Take(1)
                .ToList();

        // Every team plays once against each of the others: the matches against teams that are already in,
        // and those that wait for the teams that come later.
        var matches = tournament.TournamentNodes.OrderBy(n => n.Id).ToList();
        var teamIndex = matches.SelectMany(n => n.Teams).Select(t => t.Id).Distinct().Count();
        if (teamIndex >= tournament.Capacity) return new List<TournamentNode>();

        var teamMatches = new List<TournamentNode>();
        var position = 0;
        for (var first = 0; first < tournament.Capacity - 1; first++)
            for (var second = first + 1; second < tournament.Capacity; second++, position++)
                if (first == teamIndex || second == teamIndex)
                    teamMatches.Add(matches[position]);
        return teamMatches;
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteTournament([FromRoute] int id)
    {
        var success = await _tournamentRepository.DeleteTournamentAsync(id);
        if (!success) return NotFound();
        return NoContent();
    }

    [HttpDelete("/team/{id:int}")]
    public async Task<IActionResult> DeleteTeam([FromRoute] int id, RemoveTeamInTournamentDto tournamentDto)
    {
        var tournament = await _tournamentRepository.GetTournamentByIdAsync(id);
        if (tournament == null) return NotFound();
        foreach (var node in tournament.TournamentNodes)
        {
            var membersToRemove = node.Teams
                .Where(t => tournamentDto.TeamName == t.Name || tournamentDto.TeamId == t.Id)
                .ToList();

            foreach (var memberToRemove in membersToRemove)
            {
                node.Teams.Remove(memberToRemove);
                await _tournamentRepository.UpdateTournamentNodeAsync(node);
            }
        }

        await _tournamentRepository.UpdateTournamentAsync(tournament);
        return Ok();
    }
}