use uuid::Uuid;
use shared::ServerMessage;
use crate::lobby::GameInstance;

impl GameInstance
{
    pub fn handle_roll_dice(&mut self, pid: Uuid) -> Result<ServerMessage, String> {
        self.require_free_turn(pid)?;
        let tm = &mut self.turn_manager;
        if tm.last_roll.is_some() {
            return Err("You have already rolled this turn".to_string());
        }

        tm.next_turn()
            .map(|(roll, _)| {
                let d1 = roll / 2;
                let d2 = roll - d1;
                let mut discards_count = 0;

                if roll == 7 {
                    self.seven_roller = Some(pid);
                    self.pending_discards.clear();
                    for (&p_id, player) in &tm.bank.players {
                        let total = player.resources.get_cards_total();
                        if total > 7 {
                            self.pending_discards.insert(p_id);
                            discards_count += 1;
                        }
                    }
                }

                ServerMessage::DiceRolled {
                    player_id: pid,
                    dice_1: d1,
                    dice_2: d2,
                    discards_pending: discards_count,
                }
            })
            .map_err(|e| e.to_string())
    }
    pub fn handle_end_turn(&mut self, pid: Uuid) -> Result<ServerMessage, String> {
        self.require_rolled_turn(pid)?;

        self.turn_manager.end_turn();
        self.free_roads_remaining = 0;
        self.pending_trades.clear();
        Ok(ServerMessage::NextTurn { player_id: self.turn_manager.current_player_id })
    }
}


