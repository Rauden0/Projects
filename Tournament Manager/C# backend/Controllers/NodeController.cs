using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using TournamentBackEnd.Dtos.Node;
using TournamentBackEnd.Models.Node;
using TournamentBackEnd.Repository.NodeRepository;

namespace TournamentBackEnd.Controllers;

[Route("api/node")]
[ApiController]
public class NodeController : ControllerBase
{
    private readonly INodeRepository _nodeRepository;

    public NodeController(INodeRepository nodeRepository)
    {
        _nodeRepository = nodeRepository;
    }

    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var nodes = await _nodeRepository.GetAllNodeAsync();
        return Ok(nodes);
    }

    [AllowAnonymous]
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById([FromRoute] int id)
    {
        var node = await _nodeRepository.GetNodeByIdAsync(id);
        if (node == null) return NotFound();
        return Ok(node);
    }

    [HttpPatch("/advance/{id:int}")]
    public async Task<IActionResult> UpdateNodeAdvance([FromRoute] int id, [FromBody] UpdateNodeDto nodeDto)
    {
        var node = await _nodeRepository.GetNodeByIdAsync(id);
        if (node == null) return NotFound();

        if (node.Teams.Count != 2) return Conflict("Not enough teams");

        var team = node.Teams.Find(x => x.Id == nodeDto.TeamId || x.Name == nodeDto.TeamName);
        if (team == null) return NotFound();
        if (node.Finished) return Conflict("Already decided");

        TournamentNode? nextNode = null;
        if (node.SuccessorId != null)
        {
            nextNode = await _nodeRepository.GetNodeByIdAsync(node.SuccessorId.Value);
            if (nextNode == null) return NotFound();
            if (nextNode.Teams.Any(x => x.Id == team.Id)) return Conflict("Already advanced");
            if (nextNode.Teams.Count == 2) return Conflict("Full bracket");
        }

        node.ScoreA = Equals(node.Teams[0], team) ? 1 : 0;
        node.ScoreB = Equals(node.Teams[1], team) ? 1 : 0;
        node.Finished = true;
        nextNode?.Teams.Add(team);
        // Both matches are tracked by the same context, so they are saved together.
        await _nodeRepository.UpdateNodeAsync(node);

        return Ok(nextNode ?? node);
    }

    [HttpPut("/regress/{id:int}")]
    public async Task<IActionResult> UpdateNodeRegress([FromRoute] int id, [FromBody] UpdateNodeDto nodeDto)
    {
        var node = await _nodeRepository.GetNodeByIdAsync(id);
        if (node == null) return NotFound();
        var team = node.Teams.Find(x => x.Id == nodeDto.TeamId || x.Name == nodeDto.TeamName);

        if (team == null) return NotFound();
        if (node.Successors.IsNullOrEmpty()) return Conflict("Cant regress in a last spot");
        if (node.Finished) return Conflict("The match has already been decided");

        // The match that the team came from has to be decided again.
        foreach (var previous in node.Successors)
        {
            var previousNode = await _nodeRepository.GetNodeByIdAsync(previous.Id);
            if (previousNode == null || previousNode.Teams.All(t => t.Id != team.Id)) continue;
            previousNode.Finished = false;
            previousNode.ScoreA = 0;
            previousNode.ScoreB = 0;
        }
        node.Teams.Remove(team);
        await _nodeRepository.UpdateNodeAsync(node);

        return Ok(node);
    }
}