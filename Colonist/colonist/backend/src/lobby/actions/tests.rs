use super::*;
use crate::game::entities::board::{Board, Coordinates};
use crate::game::entities::bonus_points::BonusCard;
use crate::game::entities::building::VertexBuilding;
use crate::game::entities::turn_manager::TurnManager;
use shared::ResourceType::*;
use shared::{ClientRequest as Request, GamePhase, ResourceType, Resources};
use std::collections::{HashMap, HashSet};

/// A game of two players in regular play, the first one is on turn and has already rolled.
fn game() -> (GameInstance, Uuid, Uuid) {
    let (a, b) = (Uuid::new_v4(), Uuid::new_v4());
    let mut turn_manager = TurnManager::new(2, a);
    turn_manager.add_player_with_colour(b);
    turn_manager.last_roll = Some(8);
    let game = GameInstance {
        id: "game".into(),
        player_ids: vec![a, b],
        player_id_to_slot: HashMap::new(),
        turn_manager,
        max_players: 2,
        phase: GamePhase::RegularPlay,
        initial_settlements_placed: 4,
        pending_discards: HashSet::new(),
        seven_roller: None,
        knight_mover: None,
        pending_trades: HashMap::new(),
        next_trade_id: 1,
        free_roads_remaining: 0,
        year_of_plenty_pending: None,
        monopoly_pending: None,
        robbable_players: HashSet::new(),
        last_initial_settlement: None,
    };
    (game, a, b)
}

fn give(game: &mut GameInstance, pid: Uuid, resources: &[ResourceType], amount: u32) {
    for resource in resources {
        game.turn_manager.bank.players.get_mut(&pid).unwrap().resources.add(*resource, amount);
    }
}

fn cards(game: &GameInstance, pid: Uuid) -> u32 {
    game.turn_manager.bank.players[&pid].resources.get_cards_total()
}

fn act(game: &mut GameInstance, pid: Uuid, request: Request) -> Result<ServerMessage, String> {
    handle_game_request(pid, request, game)
}

fn some_vertex(game: &GameInstance) -> Coordinates {
    *game.turn_manager.board.vertices.keys().min().unwrap()
}

/// Edges of a path without a loop, together with the vertices it goes through.
fn path(board: &Board, start: Coordinates, length: usize) -> (Vec<Coordinates>, Vec<Coordinates>) {
    fn extend(board: &Board, vertices: &mut Vec<Coordinates>, edges: &mut Vec<Coordinates>, length: usize) -> bool {
        if edges.len() == length {
            return true;
        }
        let last = *vertices.last().unwrap();
        for edge in &board.vertices[&last].adjacent_edges {
            let (first, second) = board.edges[edge].adjacent_vertices;
            let next = if first == last { second } else { first };
            if vertices.contains(&next) {
                continue;
            }
            vertices.push(next);
            edges.push(*edge);
            if extend(board, vertices, edges, length) {
                return true;
            }
            vertices.pop();
            edges.pop();
        }
        false
    }
    let (mut vertices, mut edges) = (vec![start], vec![]);
    assert!(extend(board, &mut vertices, &mut edges, length));
    (vertices, edges)
}

#[test]
fn year_of_plenty_refuses_what_the_bank_does_not_have() {
    let (mut game, a, _) = game();
    game.year_of_plenty_pending = Some(a);

    assert!(act(&mut game, a, Request::YearOfPlentyChoice { resource1: Desert, resource2: Ore }).is_err());
    game.turn_manager.bank.game_resources.take(Ore, 18);
    assert!(act(&mut game, a, Request::YearOfPlentyChoice { resource1: Ore, resource2: Ore }).is_err());
    assert_eq!(cards(&game, a), 0);

    assert!(act(&mut game, a, Request::YearOfPlentyChoice { resource1: Ore, resource2: Wood }).is_ok());
    assert_eq!(cards(&game, a), 2);
}

#[test]
fn nothing_but_a_development_card_is_possible_before_the_roll() {
    let (mut game, a, _) = game();
    game.turn_manager.last_roll = None;
    give(&mut game, a, &[Sheep, Wheat, Ore], 5);

    assert!(act(&mut game, a, Request::BuyDevelopmentCard).is_err());
    assert!(act(&mut game, a, Request::BankTrade { give: Ore, receive: Wood }).is_err());
    assert!(act(&mut game, a, Request::EndTurn).is_err());
    assert_eq!(cards(&game, a), 15);
}

#[test]
fn dice_can_be_rolled_only_once() {
    let (mut game, a, _) = game();
    assert!(act(&mut game, a, Request::RollDice).is_err());
}

#[test]
fn robber_can_be_moved_only_after_a_seven_or_a_knight() {
    let (mut game, a, b) = game();
    let target = *game.turn_manager.board.hexes.keys().find(|c| **c != game.turn_manager.robber.pos).unwrap();
    let request = Request::MoveRobber { q: target.0, r: target.1 };

    assert!(act(&mut game, a, request.clone()).is_err());
    game.seven_roller = Some(a);
    game.pending_discards.insert(b);
    assert!(act(&mut game, a, request.clone()).is_err());
    game.pending_discards.clear();
    assert!(act(&mut game, a, Request::MoveRobber { q: 99, r: 99 }).is_err());
    assert!(act(&mut game, a, Request::EndTurn).is_err());
    assert!(act(&mut game, a, request).is_ok());
}

#[test]
fn only_a_player_next_to_the_robber_can_be_robbed_and_only_once() {
    let (mut game, a, b) = game();
    give(&mut game, b, &[Ore], 3);
    assert!(act(&mut game, a, Request::StealFromPlayer { victim_id: b }).is_err());

    let hex = *game.turn_manager.board.hexes.keys().find(|c| **c != game.turn_manager.robber.pos).unwrap();
    let corner = Board::get_adjacent_vertices(hex)[0];
    game.turn_manager.end_turn();
    game.turn_manager.build_settlement(corner, true).unwrap();
    game.turn_manager.end_turn();
    game.turn_manager.last_roll = Some(7);
    game.seven_roller = Some(a);

    act(&mut game, a, Request::MoveRobber { q: hex.0, r: hex.1 }).unwrap();
    assert!(act(&mut game, a, Request::EndTurn).is_err());
    assert!(act(&mut game, b, Request::StealFromPlayer { victim_id: a }).is_err());
    assert!(act(&mut game, a, Request::StealFromPlayer { victim_id: b }).is_ok());
    assert!(act(&mut game, a, Request::StealFromPlayer { victim_id: b }).is_err());
    assert_eq!((cards(&game, a), cards(&game, b)), (1, 2));
}

#[test]
fn half_of_the_cards_is_discarded_and_returned_to_the_bank() {
    let (mut game, a, _) = game();
    give(&mut game, a, &[Ore], 9);
    game.pending_discards.insert(a);
    let discard = |ore| Request::DiscardCards { resources: Resources { ore, ..Default::default() } };

    assert!(act(&mut game, a, discard(0)).is_err());
    assert!(act(&mut game, a, discard(5)).is_err());
    assert!(act(&mut game, a, discard(4)).is_ok());
    assert_eq!(cards(&game, a), 5);
    assert_eq!(game.turn_manager.bank.game_resources.amount_of(Ore), 23);
}

#[test]
fn nothing_is_paid_when_there_is_nothing_to_buy() {
    let (mut game, a, _) = game();
    game.turn_manager.bank.dev_cards.clear();
    give(&mut game, a, &[Sheep, Wheat, Ore], 3);
    assert!(act(&mut game, a, Request::BuyDevelopmentCard).is_err());

    let position = some_vertex(&game);
    game.turn_manager.build_settlement(position, true).unwrap();
    for _ in 0..4 {
        game.turn_manager.bank.players.get_mut(&a).unwrap().use_city().unwrap();
    }
    assert!(act(&mut game, a, Request::BuildCity { x: position.0, y: position.1 }).is_err());
    assert_eq!(cards(&game, a), 9);
}

#[test]
fn a_city_returns_one_settlement() {
    let (mut game, a, _) = game();
    let position = some_vertex(&game);
    game.turn_manager.build_settlement(position, true).unwrap();
    give(&mut game, a, &[Wheat, Ore], 3);
    act(&mut game, a, Request::BuildCity { x: position.0, y: position.1 }).unwrap();

    let player = &game.turn_manager.bank.players[&a];
    assert_eq!(player.settlements_left, 5);
    assert_eq!(player.get_victory_points(), 2);
}

#[test]
fn end_of_the_turn_cancels_free_roads_and_trades() {
    let (mut game, a, b) = game();
    give(&mut game, a, &[Ore], 1);
    give(&mut game, b, &[Wood], 1);
    game.free_roads_remaining = 2;
    act(&mut game, a, Request::TradeOffer {
        target_player_id: None,
        offer: Resources { ore: 1, ..Default::default() },
        request: Resources { lumber: 1, ..Default::default() },
    }).unwrap();

    act(&mut game, a, Request::EndTurn).unwrap();

    assert_eq!(game.free_roads_remaining, 0);
    let response = act(&mut game, b, Request::TradeResponse { offer_id: 1, accept: true }).unwrap();
    assert!(matches!(response, ServerMessage::TradeCancelled { .. }));
    assert_eq!(cards(&game, b), 1);
}

#[test]
fn an_opponents_settlement_cuts_the_longest_road() {
    let (mut game, a, b) = game();
    let start = some_vertex(&game);
    let (vertices, edges) = path(&game.turn_manager.board, start, 5);
    game.turn_manager.build_settlement(start, true).unwrap();
    for edge in &edges {
        game.turn_manager.build_road(*edge, true).unwrap();
    }
    assert_eq!(game.turn_manager.road_bonus.holder(), Some(a));
    assert_eq!(game.turn_manager.bank.players[&a].get_victory_points(), 3);

    game.turn_manager.end_turn();
    assert_eq!(game.turn_manager.current_player_id, b);
    game.turn_manager.build_settlement(vertices[3], true).unwrap();

    assert_eq!(game.turn_manager.bank.players[&a].longest_road, 3);
    assert_eq!(game.turn_manager.road_bonus.holder(), None);
    assert_eq!(game.turn_manager.bank.players[&a].get_victory_points(), 1);
}

#[test]
fn the_first_roads_start_at_the_new_settlement() {
    let (mut game, a, _) = game();
    game.phase = GamePhase::InitialPlacementRound1;
    let start = some_vertex(&game);
    let (_, edges) = path(&game.turn_manager.board, start, 2);
    act(&mut game, a, Request::BuildSettlement { x: start.0, y: start.1 }).unwrap();

    assert!(act(&mut game, a, Request::BuildRoad { x1: edges[1].0, y1: edges[1].1 }).is_err());
    assert!(act(&mut game, a, Request::BuildRoad { x1: edges[0].0, y1: edges[0].1 }).is_ok());
}

#[test]
fn opponents_see_only_the_number_of_cards() {
    let (mut game, a, b) = game();
    give(&mut game, a, &[Sheep, Wheat, Ore], 2);
    act(&mut game, a, Request::BuyDevelopmentCard).unwrap();

    let seen_by = |viewer| game.get_all_players_info(viewer).into_iter().find(|p| p.player_id == a).unwrap();
    let (own, foreign) = (seen_by(a), seen_by(b));

    assert_eq!((own.dev_cards.len(), own.resources.ore), (1, 1));
    assert_eq!((foreign.dev_cards.len(), foreign.resources.clone()), (0, Resources::default()));
    assert_eq!((foreign.dev_card_count, foreign.resource_count), (1, 3));
}

#[test]
fn the_desert_has_no_number_wherever_it_is() {
    for _ in 0..50 {
        let board = Board::new();
        for hex in board.hexes.values() {
            assert_eq!(hex.resource == Desert, hex.number == 0);
        }
    }
}

#[test]
fn a_trade_needs_different_resources_and_another_player() {
    let (mut game, a, b) = game();
    give(&mut game, a, &[Ore], 3);
    let offer = |target_player_id, request| Request::TradeOffer {
        target_player_id,
        offer: Resources { ore: 3, ..Default::default() },
        request,
    };
    let wood = Resources { lumber: 1, ..Default::default() };

    assert!(act(&mut game, a, offer(None, Resources { ore: 1, ..Default::default() })).is_err());
    assert!(act(&mut game, a, offer(Some(a), wood.clone())).is_err());
    assert!(act(&mut game, a, offer(Some(Uuid::new_v4()), wood.clone())).is_err());
    assert!(act(&mut game, a, offer(Some(b), wood)).is_ok());
}

#[test]
fn an_empty_bank_pays_only_a_single_player() {
    let (mut game, a, b) = game();
    let hex = game.turn_manager.board.hexes.values().find(|h| h.number != 0).unwrap().clone();
    // A robber in the desert blocks nothing and only this hex has buildings.
    let board = &mut game.turn_manager.board;
    board.hexes.retain(|coord, _| *coord == hex.coord);
    board.build_vertex(a, hex.adjacent_vertices[0], VertexBuilding::City);
    game.turn_manager.bank.game_resources.take(hex.resource, 18);

    let tm = &mut game.turn_manager;
    assert_eq!(tm.bank.give_resources_for_roll(&tm.board, hex.number, &tm.robber), vec![(a, hex.resource, 1)]);

    tm.bank.game_resources.add(hex.resource, 2);
    tm.board.build_vertex(b, hex.adjacent_vertices[2], VertexBuilding::Settlement);
    assert!(tm.bank.give_resources_for_roll(&tm.board, hex.number, &tm.robber).is_empty());
    assert_eq!(tm.bank.game_resources.amount_of(hex.resource), 2);
}
