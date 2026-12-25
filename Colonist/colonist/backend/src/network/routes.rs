use actix_web::{web, HttpRequest, HttpResponse, Error, get};
use actix_web_actors::ws;
use actix::Addr;
use log::info;
use serde::Deserialize;
use uuid::Uuid;
use crate::lobby::Lobby;
use crate::network::ws_worker::WsWorker;

/// The public ID is derived from the secret one. The other players see only the public ID,
/// so they cannot use it to connect as somebody else.
const PLAYER_NAMESPACE: Uuid = Uuid::from_u128(0x5b0f_4c1e_8a37_4d52_9c61_2f7e_d3a8_4b90);

fn public_player_id(secret: Uuid) -> Uuid {
    Uuid::new_v5(&PLAYER_NAMESPACE, secret.as_bytes())
}

#[derive(Deserialize)]
pub struct AuthQuery {
    /// Secret ID that only the browser of the player knows
    pub id: Option<Uuid>,
}

#[get("/ws")]
pub async fn ws_index(
    req: HttpRequest,
    stream: web::Payload,
    lobby_addr: web::Data<Addr<Lobby>>,
    query: web::Query<AuthQuery>
) -> Result<HttpResponse, Error> {
    let player_id = public_player_id(query.id.unwrap_or_else(Uuid::new_v4));
    info!("player_id: {}", player_id);
    let worker = WsWorker::new(player_id, lobby_addr.get_ref().clone());
    ws::start(worker, &req, stream)
}