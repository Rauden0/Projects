use crate::lobby::GameInstance;
use crate::game::entities::resources::ResourceSet;
use shared::ServerMessage;
use uuid::Uuid;

pub fn handle_discard_cards(pid: Uuid, resources: shared::Resources, game: &mut GameInstance) -> Result<ServerMessage, String> {
    if !game.pending_discards.contains(&pid) {
        return Err("You are not required to discard right now".to_string());
    }

    let count = game.required_discard(pid);
    let discard_set = ResourceSet::from(&resources);
    if discard_set.get_cards_total() != count {
        return Err(format!("You have to discard exactly {} cards", count));
    }

    game.turn_manager.bank.collect_from_player(pid, discard_set).map_err(|e| e.to_string())?;
    game.pending_discards.remove(&pid);

    Ok(ServerMessage::CardsDiscarded {
        player_id: pid,
        count: count as usize,
    })
}

pub fn handle_buy_dev_card(pid: Uuid, game: &mut GameInstance) -> Result<ServerMessage, String> {
    game.require_rolled_turn(pid)?;

    game.turn_manager.buy_dev_card()
        .map(|card_type| {
            ServerMessage::DevCardBought {
                player_id: pid,
                card_type: Some(card_type),
            }
        })
        .map_err(|e| e.to_string())
}

pub fn handle_play_dev_card(pid: Uuid, card: shared::DevCardType, target: Option<shared::DevCardTarget>, game: &mut GameInstance) -> Result<ServerMessage, String> {
    game.require_free_turn(pid)?;

    // The choice could never be made, so the game would be blocked.
    if card == shared::DevCardType::YearOfPlenty && game.turn_manager.bank.game_resources.get_cards_total() < 2 {
        return Err("The bank does not have two resources".to_string());
    }

    game.turn_manager.play_development_card(card.clone(), target)
        .map(|_| {
            // If a knight was played, the player must move the robber
            if card == shared::DevCardType::Knight {
                game.knight_mover = Some(pid);
            }
            // If Road Builder was played, the player gets 2 free roads
            if card == shared::DevCardType::RoadBuilding {
                game.free_roads_remaining = 2;
            }
            // If Year of Plenty was played, the player must choose 2 resources
            if card == shared::DevCardType::YearOfPlenty {
                game.year_of_plenty_pending = Some(pid);
            }
            // If Monopoly was played, the player must choose a resource type
            if card == shared::DevCardType::Monopoly {
                game.monopoly_pending = Some(pid);
            }
            ServerMessage::DevCardPlayed {
                player_id: pid,
                card_type: card,
            }
        })
        .map_err(|e| e.to_string())
}

pub fn handle_move_robber(pid: Uuid, q: i32, r: i32, game: &mut GameInstance) -> Result<ServerMessage, String> {
    if game.seven_roller != Some(pid) && game.knight_mover != Some(pid) {
        return Err("You cannot move the robber now".to_string());
    }
    if !game.pending_discards.is_empty() {
        return Err("Wait until all players discard their cards".to_string());
    }

    game.turn_manager.move_robber((q, r))
        .map(|_| {
            game.seven_roller = None; // Reset seven_roller logic
            game.knight_mover = None; // Reset knight_mover logic
            game.robbable_players = game.find_robbable_players(pid);
            ServerMessage::RobberMoved {
                player_id: pid,
                new_q: q,
                new_r: r,
            }
        })
        .map_err(|e| e.to_string())
}

pub fn handle_steal_from_player(pid: Uuid, victim_id: Uuid, game: &mut GameInstance) -> Result<ServerMessage, String> {
    if pid != game.turn_manager.current_player_id || !game.robbable_players.contains(&victim_id) {
        return Err("You cannot rob this player".to_string());
    }

    game.turn_manager.steal_card(pid, victim_id)
        .map(|resource| {
            game.robbable_players.clear();
            ServerMessage::PlayerRobbed {
                thief_id: pid,
                victim_id,
                resource,
            }
        })
        .map_err(|e| e.to_string())
}

pub fn handle_year_of_plenty_choice(
    pid: Uuid,
    resource1: shared::ResourceType,
    resource2: shared::ResourceType,
    game: &mut GameInstance,
) -> Result<ServerMessage, String> {
    if game.year_of_plenty_pending != Some(pid) {
        return Err("You don't have a pending Year of Plenty".to_string());
    }

    let mut chosen = ResourceSet::new();
    chosen.add(resource1, 1);
    chosen.add(resource2, 1);

    let tm = &mut game.turn_manager;
    // The desert is no resource and add() skips it, so the total has to be checked too.
    if chosen.get_cards_total() != 2 || !tm.bank.game_resources.can_pay(&chosen) {
        return Err("The bank does not have these resources".to_string());
    }
    tm.bank.game_resources.take_set(&chosen);

    {
        let player = tm
            .bank
            .players
            .get_mut(&pid)
            .ok_or_else(|| "Player not found".to_string())?;

        player.resources.add_set(&chosen);
    }

    game.year_of_plenty_pending = None;

    Ok(ServerMessage::YearOfPlentyResourcesReceived {
        player_id: pid,
        resource1,
        resource2,
    })
}

pub fn handle_monopoly_choice(
    pid: Uuid,
    resource: shared::ResourceType,
    game: &mut GameInstance,
) -> Result<ServerMessage, String> {
    if game.monopoly_pending != Some(pid) {
        return Err("You don't have a pending Monopoly".to_string());
    }

    let tm = &mut game.turn_manager;

    // Collect all resources of this type from all other players
    let total_stolen = tm.bank.collect_resource_from_all_to_player(pid, resource)
        .map_err(|e| e.to_string())?;

    game.monopoly_pending = None;

    Ok(ServerMessage::MonopolyResourcesStolen {
        player_id: pid,
        resource,
        total_stolen,
    })
}