use uuid::Uuid;
use shared::{ServerMessage, ResourceType};
use std::collections::HashSet;
use shared::ServerMessage::TradeCancelled;
use crate::game::entities::pending_trade::PendingTrade;
use crate::game::entities::resources::ResourceSet;
use crate::lobby::GameInstance;

pub fn handle_bank_trade(pid: Uuid, give: ResourceType, receive: ResourceType, game: &mut GameInstance) -> Result<ServerMessage, String> {
    game.require_rolled_turn(pid)?;
    if give == receive {
        return Err("Choose two different resources".to_string());
    }
    let tm = &mut game.turn_manager;

    let ratio = tm.bank.players.get(&pid)
        .map(|player| tm.bank.best_ratio(player, give))
        .unwrap_or(4);

    // Build ResourceSets for the trade
    let mut gives = ResourceSet::new();
    gives.add(give, ratio);

    let mut takes = ResourceSet::new();
    takes.add(receive, 1);

    tm.bank.trade_with_bank(pid, gives, takes)
        .map(|_| {
            ServerMessage::BankTradeCompleted {
                player_id: pid,
                gave: give,
                received: receive,
            }
        })
        .map_err(|e| e.to_string())
}

pub fn handle_trade_offer(
    pid: Uuid,
    target_player_id: Option<Uuid>,
    offer: shared::Resources,
    request: shared::Resources,
    game: &mut GameInstance
) -> Result<ServerMessage, String> {
    game.require_rolled_turn(pid)?;

    let offering = ResourceSet::from(&offer);
    if offering.get_cards_total() == 0 || ResourceSet::from(&request).get_cards_total() == 0 {
        return Err("Both sides of a trade have to give something".to_string());
    }

    // Giving cards away is not allowed, not even hidden in a trade like 3 ore for 1 ore.
    if offering.amounts.iter().any(|(res, amount)| *amount > 0 && ResourceSet::from(&request).amount_of(*res) > 0) {
        return Err("You cannot trade a resource for the same resource".to_string());
    }
    if target_player_id.is_some_and(|target| target == pid || !game.player_ids.contains(&target)) {
        return Err("Choose another player of this game".to_string());
    }

    // Check if proposer has the resources
    let can_afford = game.turn_manager.bank.players.get(&pid)
        .is_some_and(|player| player.can_pay(&offering));

    if !can_afford {
        return Err("You don't have enough resources for this trade".to_string());
    }

    let offer_id = game.next_trade_id;
    game.next_trade_id += 1;

    let pending_trade = PendingTrade {
        offer_id,
        proposer_id: pid,
        target_player_id,
        offering: offer.clone(),
        requesting: request.clone(),
        declined_by: HashSet::new(),
    };
    game.pending_trades.insert(offer_id, pending_trade);

    Ok(ServerMessage::TradeProposed {
        offer_id,
        proposer_id: pid,
        target_player_id,
        offering: offer,
        requesting: request,
    })
}

pub fn handle_trade_response(pid: Uuid, offer_id: u64, accept: bool, game: &mut GameInstance) -> Result<ServerMessage, String> {
    let trade = game.pending_trades.get(&offer_id).cloned();
    let tm = &mut game.turn_manager;

    match trade {
        // Already finished 
        None => Ok(TradeCancelled {
            offer_id,
        }),
        Some(trade) => {
            if trade.proposer_id == pid {
                return Err("You cannot respond to your own trade".to_string());
            } else if trade.target_player_id.is_some() && trade.target_player_id != Some(pid) {
                return Err("This trade was not offered to you".to_string());
            } else if trade.declined_by.contains(&pid) {
                return Err("You already declined this trade".to_string());
            }

            if !accept {
                // DECLINE LOGIC
                if let Some(pending_trade) = game.pending_trades.get_mut(&offer_id) {
                    pending_trade.declined_by.insert(pid);
                }

                // Check if all eligible players declined
                let eligible_count = if trade.target_player_id.is_some() {
                    1
                } else {
                    game.player_ids.len() - 1
                };

                let declined_count = game.pending_trades.get(&offer_id)
                    .map(|t| t.declined_by.len())
                    .unwrap_or(0);

                if declined_count >= eligible_count {
                    game.pending_trades.remove(&offer_id);
                }

                Ok(ServerMessage::TradeDeclined {
                    offer_id,
                    decliner_id: pid,
                })
            } else {
                // ACCEPT LOGIC
                let proposer_gives = ResourceSet::from(&trade.offering);
                let accepter_gives = ResourceSet::from(&trade.requesting);
                let can_afford = |player_id: Uuid, cost: &ResourceSet| {
                    tm.bank.players.get(&player_id).is_some_and(|player| player.can_pay(cost))
                };
                let proposer_can_afford = can_afford(trade.proposer_id, &proposer_gives);
                let accepter_can_afford = can_afford(pid, &accepter_gives);

                if !proposer_can_afford {
                    // Nobody can accept this offer any more
                    game.pending_trades.remove(&offer_id);
                    Ok(TradeCancelled { offer_id })
                } else if !accepter_can_afford {
                    Err("You don't have enough resources for this trade".to_string())
                } else {
                    if let Err(e) = tm.bank.collect_from_player_to_player(trade.proposer_id, pid, &proposer_gives) {
                        return Err(format!("Trade failed: {}", e));
                    }

                    if let Err(e) = tm.bank.collect_from_player_to_player(pid, trade.proposer_id, &accepter_gives) {
                        let _ = tm.bank.collect_from_player_to_player(pid, trade.proposer_id, &proposer_gives);
                        return Err(format!("Trade failed: {}", e));
                    }

                    game.pending_trades.remove(&offer_id);

                    Ok(ServerMessage::TradeCompleted {
                        offer_id,
                        proposer_id: trade.proposer_id,
                        accepter_id: pid,
                        proposer_gave: trade.offering.clone(),
                        accepter_gave: trade.requesting.clone(),
                    })
                }
            }
        }
    }
}

pub fn handle_cancel_trade(pid: Uuid, offer_id: u64, game: &mut GameInstance) -> Result<ServerMessage, String> {
    let trade = game.pending_trades.get(&offer_id);
    match trade {
        None => Err("Trade not found".to_string()),
        Some(trade) => {
            if trade.proposer_id != pid {
                Err("You can only cancel your own trades".to_string())
            } else {
                game.pending_trades.remove(&offer_id);
                Ok(ServerMessage::TradeCancelled { offer_id })
            }
        }
    }
}