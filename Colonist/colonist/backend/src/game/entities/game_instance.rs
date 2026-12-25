use crate::game::entities::board::{Board, Coordinates};
use crate::game::entities::bonus_points::BonusCard;
use crate::game::entities::pending_trade::PendingTrade;
use crate::game::entities::turn_manager::TurnManager;
use serde::{Deserialize, Serialize};
use shared::GamePhase;
use std::collections::{HashMap, HashSet};
use uuid::Uuid;

#[derive(Serialize, Deserialize, Clone)]
pub struct GameInstance {
    pub id: String,
    pub player_ids: Vec<Uuid>,  // player IDs in join order
    pub player_id_to_slot: HashMap<Uuid, usize>,  // Maps connection ID to game slot (0-3)
    pub turn_manager: TurnManager,
    pub max_players: usize,
    pub phase: GamePhase,
    pub initial_settlements_placed: usize,  // Track how many initial settlements have been placed
    pub pending_discards: HashSet<Uuid>,  // Players who still need to discard
    pub seven_roller: Option<Uuid>,  // Player who rolled 7 and needs to move robber
    pub knight_mover: Option<Uuid>,  // Player who played a knight and needs to move robber
    pub free_roads_remaining: u8,  // Free roads from Road Builder card
    pub year_of_plenty_pending: Option<Uuid>,  // Player who played Year of Plenty and needs to choose resources
    pub monopoly_pending: Option<Uuid>,
    #[serde(default)]
    pub robbable_players: HashSet<Uuid>,  // Players the current player can steal from after moving the robber
    #[serde(default)]
    pub last_initial_settlement: Option<Coordinates>,  // The road placed during the setup has to start here
    #[serde(skip)]
    pub pending_trades: HashMap<u64, PendingTrade>,  // Active trade offers
    #[serde(skip)]
    pub next_trade_id: u64,  // Counter for trade IDs
}
impl GameInstance {
    pub fn get_all_players_info(&self, viewer: Uuid) -> Vec<shared::PlayerInfo> {
        self.player_ids.iter()
            .filter_map(|&pid| self.turn_manager.get_player_info(pid))
            .map(|p| {
                let mut info = p.to_info(viewer);
                info.has_longest_road = self.turn_manager.road_bonus.holder() == Some(p.id);
                info.has_largest_army = self.turn_manager.army_bonus.holder() == Some(p.id);
                info
            })
            .collect()
    }

    /// The player is on turn, the setup is over and nothing else has to be resolved first.
    pub fn require_free_turn(&self, pid: Uuid) -> Result<(), String> {
        if pid != self.turn_manager.current_player_id {
            return Err("Wait for your turn!".into());
        }
        if self.phase != GamePhase::RegularPlay {
            return Err("Not possible during initial placement!".into());
        }
        if !self.pending_discards.is_empty() {
            return Err("Wait until all players discard their cards".into());
        }
        if self.seven_roller.is_some() || self.knight_mover.is_some() {
            return Err("Move the robber first".into());
        }
        if !self.robbable_players.is_empty() {
            return Err("Choose a player to rob first".into());
        }
        if self.year_of_plenty_pending.is_some() || self.monopoly_pending.is_some() {
            return Err("Choose the resources for your card first".into());
        }
        Ok(())
    }

    /// Building, buying and trading is only possible after the roll.
    pub fn require_rolled_turn(&self, pid: Uuid) -> Result<(), String> {
        self.require_free_turn(pid)?;
        if self.turn_manager.last_roll.is_none() {
            return Err("Roll the dice first".into());
        }
        Ok(())
    }

    pub fn required_discard(&self, pid: Uuid) -> u32 {
        self.turn_manager.get_player_info(pid)
            .map(|p| p.resources.get_cards_total() / 2)
            .unwrap_or(0)
    }

    /// Opponents with a building next to the robber who have a card to steal.
    pub fn find_robbable_players(&self, thief: Uuid) -> HashSet<Uuid> {
        Board::get_adjacent_vertices(self.turn_manager.robber.pos)
            .iter()
            .filter_map(|coord| self.turn_manager.board.vertices.get(coord)?.owner)
            .filter(|owner| *owner != thief)
            .filter(|owner| {
                self.turn_manager.get_player_info(*owner)
                    .is_some_and(|p| p.resources.get_cards_total() > 0)
            })
            .collect()
    }

    pub fn can_build_settlement_in_phase(&self, pid: Uuid) -> Result<(), String> {
        let building_count = self.turn_manager.board.get_number_of_buildings(pid);

        match self.phase {
            GamePhase::InitialPlacementRound1 => {
                // Round 1: Exactly 0 buildings allowed before placement
                if building_count >= 1 {
                    return Err("You must place exactly one settlement in the first round.".into());
                }
            }
            GamePhase::InitialPlacementRound2 => {
                // Round 2: Exactly 1 building allowed before placement
                if building_count >= 2 {
                    return Err("You have already placed your second initial settlement.".into());
                }
                if building_count < 1 {
                    return Err("Invalid state: Missing first settlement.".into());
                }
            }
            _ => {}
        }
        Ok(())
    }
    pub fn can_build_road_in_phase(&self, pid: Uuid, edge: Coordinates) -> Result<(), String> {
        let road_count = self.turn_manager.board.get_number_of_roads(pid);
        let settlement_count = self.turn_manager.board.get_number_of_buildings(pid);
        match self.phase {
            GamePhase::InitialPlacementRound1 | GamePhase::InitialPlacementRound2 => {
                if road_count >= settlement_count {
                    return Err("You must place a settlement before placing a road.".into());
                }
                let touches_new_settlement = self.turn_manager.board.edges.get(&edge)
                    .map(|e| [e.adjacent_vertices.0, e.adjacent_vertices.1])
                    .zip(self.last_initial_settlement)
                    .is_some_and(|(ends, settlement)| ends.contains(&settlement));
                if !touches_new_settlement {
                    return Err("The road must start at the settlement you have just placed.".into());
                }
            }
            _ => {}
        }
        Ok(())
    }
}
