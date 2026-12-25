use crate::game::entities::game_instance::GameInstance;
use crate::repository::game_repository::GameRepository;
use log::error;
use tokio::sync::mpsc::{unbounded_channel, UnboundedSender};

enum Change {
    Save(Box<GameInstance>),
    Delete(String),
}

/// Writes the games to the database in the background, always in the order in which they changed.
#[derive(Clone)]
pub struct GameStorage {
    changes: UnboundedSender<Change>,
}

impl GameStorage {
    pub fn start(repository: GameRepository) -> Self {
        let (changes, mut queue) = unbounded_channel();
        actix::spawn(async move {
            while let Some(change) = queue.recv().await {
                let result = match change {
                    Change::Save(game) => repository.save_game_instance(&game).await,
                    Change::Delete(game_id) => repository.delete_game_instance(&game_id).await,
                };
                if let Err(e) = result {
                    error!("Saving the game failed: {}", e);
                }
            }
        });
        Self { changes }
    }

    pub fn save(&self, game: GameInstance) {
        self.send(Change::Save(Box::new(game)));
    }

    pub fn delete(&self, game_id: String) {
        self.send(Change::Delete(game_id));
    }

    fn send(&self, change: Change) {
        if self.changes.send(change).is_err() {
            error!("The task saving games has stopped");
        }
    }
}
