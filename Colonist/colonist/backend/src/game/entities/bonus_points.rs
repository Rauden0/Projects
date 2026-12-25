use std::collections::HashMap;
use serde::{Deserialize, Serialize};
use uuid::Uuid;
use crate::game::entities::player::Player;

pub trait BonusCard {

    fn points(&self) -> u8;

    fn holder(&self) -> Option<Uuid>;
    fn set_holder(&mut self, holder: Option<Uuid>);

    fn minimum_number(&self) -> usize;

    fn player_number(&self, player: &Player) -> usize;

    /// The holder keeps the card until somebody has strictly more than them.
    fn recalculate(&mut self, players: &mut HashMap<Uuid, Player>) {
        let best_value = players.values().map(|p| self.player_number(p)).max().unwrap_or(0);
        let mut best_players = players
            .iter()
            .filter(|(_, p)| self.player_number(p) == best_value)
            .map(|(pid, _)| *pid);

        let old_holder = self.holder();
        let new_holder = if best_value < self.minimum_number() {
            None
        } else if let Some(holder) = best_players.clone().find(|pid| Some(*pid) == old_holder) {
            Some(holder)
        } else {
            let first = best_players.next();
            if best_players.next().is_some() { None } else { first }
        };

        if new_holder == old_holder {
            return;
        }

        if let Some(player) = old_holder.and_then(|pid| players.get_mut(&pid)) {
            for _ in 0..self.points() {
                player.remove_victory_point();
            }
        }
        if let Some(player) = new_holder.and_then(|pid| players.get_mut(&pid)) {
            for _ in 0..self.points() {
                player.add_victory_point();
            }
        }
        self.set_holder(new_holder);
    }
}

#[derive(Serialize, Deserialize, Clone)]
pub struct LongestRoad {
    holder: Option<Uuid>,
}

impl LongestRoad {
    pub fn new() -> Self {
        Self {
            holder: None,
        }
    }
}

impl BonusCard for LongestRoad {
    fn points(&self) -> u8 { 2 }
    fn holder(&self) -> Option<Uuid> { self.holder }
    fn set_holder(&mut self, h: Option<Uuid>) { self.holder = h }
    fn minimum_number(&self) -> usize { 5 }
    fn player_number(&self, player: &Player) -> usize {
        player.longest_road
    }
}

#[derive(Serialize, Deserialize, Clone)]
pub struct BiggestArmy {
    holder: Option<Uuid>,
}

impl BiggestArmy {
    pub fn new() -> Self {
        Self {
            holder: None,
        }
    }
}

impl BonusCard for BiggestArmy {
    fn points(&self) -> u8 { 2 }
    fn holder(&self) -> Option<Uuid> { self.holder }
    fn set_holder(&mut self, h: Option<Uuid>) { self.holder = h }
    fn minimum_number(&self) -> usize { 3 }
    fn player_number(&self, player: &Player) -> usize {
        player.knight_played
    }
}
