use super::{Lobby, actions};
use crate::network::message::{ClientActorMessage, Connect, Disconnect};
use actions::handle_game_request;
use actix::prelude::*;
use log::info;
use shared::ServerMessage::MustMoveRobber;
use shared::{ClientRequest, GamePhase, ServerMessage};

impl Handler<Connect> for Lobby {
    type Result = ();
    fn handle(&mut self, msg: Connect, _: &mut Context<Self>) {
        let pid = msg.player_id;
        info!("Player {} connected via WebSocket", pid);
        self.sessions.insert(pid, msg.addr);
        if let Some(game_id) = self.player_to_game.get(&pid).cloned() {
            if self.games.contains_key(&game_id) {
                info!(
                    "Player {} recognized in game {}. Restoring state...",
                    pid, game_id
                );
                self.send_server_msg(
                    pid,
                    ServerMessage::Joined {
                        player_id: pid,
                        game_id: game_id.clone(),
                    },
                );
                self.send_full_sync(pid, &game_id);
                return;
            }
        }
        self.broadcast_lobby_status();
    }
}

impl Handler<Disconnect> for Lobby {
    type Result = ();
    fn handle(&mut self, msg: Disconnect, _: &mut Context<Self>) {
        // After a page reload the new connection may be registered before the old one closes.
        if self.sessions.get(&msg.player_id) != Some(&msg.addr) {
            return;
        }
        info!("Player {} disconnected", msg.player_id);
        self.sessions.remove(&msg.player_id);
    }
}

impl Handler<ClientActorMessage> for Lobby {
    type Result = ();
    fn handle(&mut self, msg: ClientActorMessage, _: &mut Context<Self>) {
        let pid = msg.player_id;

        match msg.req {
            ClientRequest::CreateGame { .. }
            | ClientRequest::JoinGame { .. }
            | ClientRequest::GetLobbyList | ClientRequest::LeaveGame {..} => {
                actions::handle_lobby_action(self, pid, msg.req);
                return;
            }
            _ => {}
        }

        let gid = match self.player_to_game.get(&pid) {
            Some(id) => id.clone(),
            None => return self.send_error(pid, "You are not in a game"),
        };
        let Some(game) = self.games.get_mut(&gid) else {
            return self.send_error(pid, "Game not found");
        };
        let phase_before = game.phase.clone();
        let action_result = handle_game_request(pid, msg.req, game);

        match action_result {
            Ok(msg) => {
                if let ServerMessage::DevCardBought { player_id, card_type } = &msg {
                    // The others may only learn that a card was bought.
                    let public_msg = ServerMessage::DevCardBought { player_id: *player_id, card_type: None };
                    let private_msg = ServerMessage::DevCardBought { player_id: *player_id, card_type: card_type.clone() };
                    for other in game.player_ids.clone() {
                        let msg = if other == pid { private_msg.clone() } else { public_msg.clone() };
                        self.send_server_msg(other, msg);
                    }
                } else if let ServerMessage::PlayerRobbed { thief_id, victim_id, .. } = &msg {
                    // Only the two players may learn which card was stolen.
                    let public_msg = ServerMessage::PlayerRobbed { thief_id: *thief_id, victim_id: *victim_id, resource: None };
                    for other in game.player_ids.clone() {
                        let is_involved = other == *thief_id || other == *victim_id;
                        self.send_server_msg(other, if is_involved { msg.clone() } else { public_msg.clone() });
                    }
                } else {
                    self.broadcast_to_game(&gid, msg.clone());
                }

                if let ServerMessage::TradeDeclined { offer_id, .. } = &msg {
                    let is_closed = self.games.get(&gid).is_some_and(|g| !g.pending_trades.contains_key(offer_id));
                    if is_closed {
                        self.broadcast_to_game(&gid, ServerMessage::TradeCancelled { offer_id: *offer_id });
                    }
                }

                let mut players_must_discard = Vec::new();

                if let ServerMessage::DiceRolled { dice_1, dice_2, .. } = &msg {
                    if (dice_1 + dice_2) == 7 {
                        if let Some(game) = self.games.get(&gid) {
                            for &p_id in &game.pending_discards {
                                players_must_discard.push((p_id, game.required_discard(p_id) as usize));
                            }
                        }
                        info!("7 rolled! Sending ResourceUpdate BEFORE MustDiscardCards");
                        if players_must_discard.is_empty() {
                            self.send_server_msg(pid, MustMoveRobber { player_id: pid })
                        }
                        self.broadcast_resource_updates(&gid);
                        self.broadcast_players_update(&gid);
                    }
                }

                let resource_update_needed = matches!(msg,
                    ServerMessage::DiceRolled{..} | ServerMessage::Built{..} |
                    ServerMessage::CardsDiscarded{..} | ServerMessage::BankTradeCompleted{..} |
                    ServerMessage::TradeCompleted{..} | ServerMessage::PlayerRobbed{..} |
                    ServerMessage::DevCardBought{..} | ServerMessage::DevCardPlayed{..} |
                    ServerMessage::YearOfPlentyResourcesReceived{..} |
                    ServerMessage::MonopolyResourcesStolen{..}
                );

                if resource_update_needed {
                    self.broadcast_resource_updates(&gid);
                    self.broadcast_players_update(&gid);
                }

                if let ServerMessage::Built { structure_type, .. } = &msg {
                    if structure_type == "ROAD" {
                        if phase_before != GamePhase::RegularPlay {
                            self.advance_initial_placement(&gid);
                            if let Some(game) = self.games.get(&gid) {
                                let new_phase = game.phase.clone();
                                let player_id = game.turn_manager.current_player_id;
                                if new_phase != phase_before {
                                    self.broadcast_to_game(&gid, ServerMessage::PhaseChanged { new_phase });
                                }
                                self.broadcast_to_game(&gid, ServerMessage::NextTurn { player_id });
                            }
                        }

                        // Send MustPlaceRoads if there are still free roads remaining from Road Builder
                        if let Some(game) = self.games.get(&gid) {
                            if game.free_roads_remaining > 0 {
                                self.send_server_msg(pid, ServerMessage::MustPlaceRoads {
                                    player_id: pid,
                                    roads_remaining: game.free_roads_remaining,
                                });
                            }
                        }
                    }
                }

                for (conn_id, count) in players_must_discard {
                    self.send_server_msg(
                        conn_id,
                        ServerMessage::MustDiscardCards {
                            player_id: conn_id,
                            count,
                        },
                    );
                }

                if matches!(msg, ServerMessage::CardsDiscarded { .. }) {
                    if let Some(game) = self.games.get(&gid) {
                        if game.pending_discards.is_empty() && game.seven_roller.is_some() {
                            let roller = game.seven_roller.unwrap();
                            self.send_server_msg(
                                roller,
                                MustMoveRobber { player_id: roller },
                            );
                        }
                    }
                }

                // Send MustMoveRobber when a knight card is played
                if let ServerMessage::DevCardPlayed {
                    card_type: shared::DevCardType::Knight,
                    ..
                } = &msg
                {
                    if let Some(game) = self.games.get(&gid) {
                        if let Some(knight_player) = game.knight_mover {
                            self.send_server_msg(
                                knight_player,
                                MustMoveRobber {
                                    player_id: knight_player,
                                },
                            );
                        }
                    }
                }
                // Victory Point cards auto-grant on purchase, not play
                if let ServerMessage::DevCardBought { card_type: Some(shared::DevCardType::VictoryPoint), .. } = &msg {
                    self.send_secret_victory_points_to_player(pid, &gid);
                }

                // Send MustPlaceRoads when a Road Builder card is played
                if let ServerMessage::DevCardPlayed { card_type: shared::DevCardType::RoadBuilding, .. } = &msg {
                    if let Some(game) = self.games.get(&gid) {
                        if game.free_roads_remaining > 0 {
                            self.send_server_msg(pid, ServerMessage::MustPlaceRoads {
                                player_id: pid,
                                roads_remaining: game.free_roads_remaining,
                            });
                        }
                    }
                }

                // Send MustChooseYearOfPlentyResources when Year of Plenty card is played
                if let ServerMessage::DevCardPlayed { card_type: shared::DevCardType::YearOfPlenty, .. } = &msg {
                    if let Some(game) = self.games.get(&gid) {
                        if game.year_of_plenty_pending.is_some() {
                            self.send_server_msg(pid, ServerMessage::MustChooseYearOfPlentyResources {
                                player_id: pid,
                            });
                        }
                    }
                }

                // Send MustChooseMonopolyResource when Monopoly card is played
                if let ServerMessage::DevCardPlayed { card_type: shared::DevCardType::Monopoly, .. } = &msg {
                    if let Some(game) = self.games.get(&gid) {
                        if game.monopoly_pending.is_some() {
                            self.send_server_msg(pid, ServerMessage::MustChooseMonopolyResource {
                                player_id: pid,
                            });
                        }
                    }
                }

                // G. Can Rob Players (After MoveRobber)
                if matches!(msg, ServerMessage::RobberMoved { .. }) {
                    if let Some(game) = self.games.get(&gid) {
                        self.send_server_msg(
                            pid,
                            ServerMessage::CanRobPlayers {
                                player_ids: game.robbable_players.iter().copied().collect(),
                            },
                        );
                    }
                }
            }
            Err(e) => return self.send_error(pid, &e),
        }

        self.finish_game_if_won(&gid);
        self.save_game(&gid);
        if self.games.get(&gid).is_some_and(|game| game.turn_manager.game_over) {
            self.close_game(&gid);
        }
    }
}

impl Lobby {
    /// A player can only win during their own turn.
    fn finish_game_if_won(&mut self, gid: &str) {
        let Some(game) = self.games.get_mut(gid) else { return };
        let player_id = game.turn_manager.current_player_id;
        if game.turn_manager.has_player_won(player_id) {
            let secret_victory_points = game.turn_manager.player_secret_victory_points(player_id);
            self.broadcast_to_game(gid, ServerMessage::PlayerWon { player_id, secret_victory_points });
        }
    }

    /// Frees the players of a finished game, so that they can join another one.
    fn close_game(&mut self, gid: &str) {
        self.games.remove(gid);
        self.player_to_game.retain(|_, game_id| game_id != gid);
        self.broadcast_lobby_status();
    }
}
