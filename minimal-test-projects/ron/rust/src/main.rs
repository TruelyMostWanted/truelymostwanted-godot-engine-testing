//! The Rust side of the example: writes the enemies for the game and checks the files the game saved.
//! Only real structs and enums, never `ron::Value`: that one drops the names, so it would prove nothing.

use ron::extensions::Extensions;
use ron::ser::{to_string_pretty, PrettyConfig};
use serde::de::DeserializeOwned;
use serde::{Deserialize, Serialize};
use std::collections::BTreeMap;
use std::error::Error;
use std::path::Path;
use std::process::ExitCode;
use std::{env, fs};

#[derive(Debug, PartialEq, Serialize, Deserialize)]
struct Enemy {
    name: String,
    hp: i32,
    speed: f32,
    state: State,
    attack: Attack,
    armor: Option<i32>,
    pet: Option<String>,
    rank: char,
    position: (i32, i32),
    weak_to: Vec<Element>,
    loot: BTreeMap<u32, String>,
    id: u128,
}

#[derive(Debug, PartialEq, Serialize, Deserialize)]
enum State {
    Up,
    MoveLeft,
}

#[derive(Debug, PartialEq, Serialize, Deserialize)]
enum Attack {
    Fire(i32),
    Ice { damage: i32, seconds: f32 },
}

#[derive(Debug, PartialEq, Serialize, Deserialize)]
enum Element {
    Fire,
    Ice,
}

#[derive(Debug, PartialEq, Serialize, Deserialize)]
struct Boss {
    name: String,
    hp: i32,
    reward: Gold,
}

/// Is written as `200` and not as `(200)`, because boss.ron switches on `unwrap_newtypes`.
#[derive(Debug, PartialEq, Serialize, Deserialize)]
struct Gold(u32);

fn enemies() -> Vec<Enemy> {
    vec![
        Enemy {
            name: "Orc".to_string(),
            hp: 12,
            speed: 2.0,
            state: State::Up,
            attack: Attack::Fire(5),
            armor: Some(3),
            pet: None,
            rank: 'A',
            position: (4, 2),
            weak_to: vec![Element::Ice, Element::Fire],
            loot: BTreeMap::from([(10, "Coin".to_string()), (50, "Axe".to_string())]),
            id: u128::MAX,
        },
        Enemy {
            name: "Goblin".to_string(),
            hp: 7,
            speed: 1.5,
            state: State::MoveLeft,
            attack: Attack::Ice {
                damage: 2,
                seconds: 0.5,
            },
            armor: Some(1),
            pet: Some("Wolf".to_string()),
            rank: 'C',
            position: (-3, 8),
            weak_to: vec![Element::Fire],
            loot: BTreeMap::from([(5, "Coin".to_string())]),
            id: 7,
        },
    ]
}

fn boss() -> Boss {
    Boss {
        name: "Dragon".to_string(),
        hp: 500,
        reward: Gold(200),
    }
}

fn write(folder: &Path) -> Result<(), Box<dyn Error>> {
    fs::create_dir_all(folder)?;
    // `\n` on every system: the default on Windows is `\r\n`.
    let config = PrettyConfig::new().new_line("\n");
    let named = config.clone().struct_names(true);
    fs::write(folder.join("enemies.ron"), to_string_pretty(&enemies(), named)?)?;
    let unwrapped = config.extensions(Extensions::UNWRAP_NEWTYPES);
    fs::write(folder.join("boss.ron"), to_string_pretty(&boss(), unwrapped)?)?;
    println!("enemies.ron and boss.ron written to {}", folder.display());
    Ok(())
}

fn read<T: DeserializeOwned>(path: &Path) -> Result<T, Box<dyn Error>> {
    let text = fs::read_to_string(path).map_err(|error| format!("{}: {error}", path.display()))?;
    let value = ron::from_str(&text).map_err(|error| format!("{}:{error}", path.display()))?;
    Ok(value)
}

fn check(folder: &Path) -> Result<(), Box<dyn Error>> {
    // The game changed one number of each file. Everything else has to be as it was.
    let mut expected = enemies();
    expected[0].hp = 15;
    for name in ["enemies_plain.ron", "enemies_class.ron"] {
        let found: Vec<Enemy> = read(&folder.join(name))?;
        // Enemies you added in the editor may stand behind the two.
        if !found.starts_with(&expected) {
            return Err(format!("{name}: expected {expected:#?}, found {found:#?}").into());
        }
        let orc = &found[0];
        println!("{name}: {} enemies, the orc has {} hp and {:?}", found.len(), orc.hp, orc.attack);
    }

    let mut expected = boss();
    expected.hp = 600;
    let found: Boss = read(&folder.join("boss.ron"))?;
    if found != expected {
        return Err(format!("boss.ron: expected {expected:#?}, found {found:#?}").into());
    }
    println!("boss.ron: {} has {} hp and {:?}", found.name, found.hp, found.reward);
    Ok(())
}

fn main() -> ExitCode {
    let arguments: Vec<String> = env::args().skip(1).collect();
    let result = match arguments.as_slice() {
        [command, folder] if command == "write" => write(Path::new(folder)),
        [command, folder] if command == "check" => check(Path::new(folder)),
        _ => Err("Usage: enemy-tool write <folder> | enemy-tool check <folder>".into()),
    };
    match result {
        Ok(()) => ExitCode::SUCCESS,
        Err(error) => {
            eprintln!("{error}");
            ExitCode::FAILURE
        }
    }
}
