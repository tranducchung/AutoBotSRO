# Name: Character Info
# Description: Displays details for the character currently loaded in OasisBot.
# Author: RSBot
# Version: 1.0

import json
import os
import time

import OasisBot

_gui = None
GOLD_TIME_ITEM_CODE = "PACKAGE_ITEM_MALL_PREMIUM_VIETNAM_GOLDTIME_PLUS"
SETTINGS_FILE_NAME = "CharacterInfo.guild_storage.json"
DEFAULT_COORDINATES = {
	"guild": ("", ""),
	"blacksmith": ("6372", "1099"),
	"restock": ("6383", "1116"),
}
COORDINATE_ROWS = [
	("guild", "Guild NPC X / Y (trống = Chang'an)"),
	("blacksmith", "Thợ rèn X / Y"),
	("restock", "F10 restock X / Y"),
]
_labels = {}
_last_values = {}
_coordinate_inputs = {}
_status_label = None
_session_active = False
_show_character_after = 0.0
_secondary_refresh_after = 0.0
_secondary_refresh_interval = 5.0


def on_load():
	global _gui, _labels, _last_values, _coordinate_inputs, _status_label
	global _session_active, _show_character_after, _secondary_refresh_after

	_gui = OasisBot.GUI("Character Info")
	rows = [
		("name", "Character: -"),
		("gold", "Gold: -"),
		("gold_time", "Gold time: -"),
		("masteries", "Skill trees: -"),
	]
	_labels = {
		key: _gui.Label(text, 16, 16 + index * 32, 440, 26)
		for index, (key, text) in enumerate(rows)
	}

	saved = _load_coordinate_settings()
	_coordinate_inputs = {}
	coordinate_y = 16 + len(rows) * 32
	for index, (key, text) in enumerate(COORDINATE_ROWS):
		y = coordinate_y + index * 32
		_gui.Label(text, 16, y, 240, 26)
		x_value, y_value = saved.get(key, DEFAULT_COORDINATES[key])
		_coordinate_inputs[key] = (
			_gui.TextBox(x_value, 260, y, 90, 26, None),
			_gui.TextBox(y_value, 360, y, 90, 26, None),
		)

	button_y = coordinate_y + len(COORDINATE_ROWS) * 32
	_gui.Button("Guild Storage + Restock", 16, button_y, 220, 32, _on_guild_storage_restock_button_click)
	_gui.Button("Stop", 244, button_y, 80, 32, _on_stop_button_click)
	_status_label = _gui.Label("", 16, button_y + 40, 440, 26)
	_last_values = {}
	_session_active = False
	_show_character_after = 0.0
	_secondary_refresh_after = 0.0
	_reset_labels()


def _settings_path():
	return os.path.join(OasisBot.get_config_dir(), SETTINGS_FILE_NAME)


def _load_coordinate_settings():
	try:
		with open(_settings_path(), "r") as settings_file:
			data = json.load(settings_file)
		return {key: (str(pair[0]), str(pair[1])) for key, pair in data.items() if key in DEFAULT_COORDINATES}
	except Exception:
		return {}


def _save_coordinate_settings(values):
	try:
		with open(_settings_path(), "w") as settings_file:
			json.dump({key: list(pair) for key, pair in values.items()}, settings_file, indent=2)
	except Exception:
		pass


def _parse_coordinate(text):
	text = (text or "").strip()
	if not text:
		return 0.0
	return float(text.replace(",", "."))


def _read_coordinates():
	values = {}
	for key, (x_input, y_input) in _coordinate_inputs.items():
		values[key] = (x_input.get_text().strip(), y_input.get_text().strip())
	return values


def _reset_labels():
	if not _labels:
		return
	_set_label("name", "Character: -")
	_set_label("gold", "Gold: -")
	_set_label("gold_time", "Gold time: -")
	_set_label("masteries", "Skill trees: -")


def _on_guild_storage_restock_button_click():
	if not _session_active:
		return

	values = _read_coordinates()
	try:
		guild = (_parse_coordinate(values["guild"][0]), _parse_coordinate(values["guild"][1]))
		blacksmith = (_parse_coordinate(values["blacksmith"][0]), _parse_coordinate(values["blacksmith"][1]))
		restock = (_parse_coordinate(values["restock"][0]), _parse_coordinate(values["restock"][1]))
	except ValueError:
		_status_label.set_text("Tọa độ không hợp lệ: chỉ nhập số.")
		return

	_save_coordinate_settings(values)
	_status_label.set_text("")
	OasisBot.move_to_guild_storage_then_restock_mall(
		guild[0], guild[1], blacksmith[0], blacksmith[1], restock[0], restock[1]
	)


def _on_stop_button_click():
	OasisBot.stop_guild_storage_restock()


def on_disconnect():
	global _session_active, _show_character_after
	OasisBot.stop_guild_storage_restock()
	_session_active = False
	_show_character_after = 0.0
	_reset_labels()


def on_enter_game():
	global _session_active, _show_character_after, _secondary_refresh_after
	_session_active = True
	_show_character_after = time.monotonic() + 3.0
	_secondary_refresh_after = 0.0
	_reset_labels()


def _set_label(key, text):
	if _last_values.get(key) == text:
		return
	_last_values[key] = text
	_labels[key].set_text(text)


def _set_gold_from_character(character):
	gold = character.get("gold")
	gold_text = "Gold: {:,}".format(gold) if gold is not None else "Gold: Unavailable"
	_set_label("gold", gold_text)


def _update_masteries():
	try:
		masteries = OasisBot.get_mastery()
		active_masteries = [
			"{} ({})".format(mastery.get("name") or mastery.get("id"), mastery.get("level"))
			for mastery in masteries
			if mastery.get("level", 0) > 0
		]
		display = ", ".join(active_masteries) if active_masteries else "None"
		tree_text = "Skill trees: {}".format(display)
	except Exception:
		tree_text = "Skill trees: Unavailable"

	_set_label("masteries", tree_text)


def _update_gold_time():
	try:
		active = OasisBot.is_item_buff_active(GOLD_TIME_ITEM_CODE)
		gold_time_text = "Gold time: Active" if active else "Gold time: Not active"
	except Exception:
		gold_time_text = "Gold time: Unavailable"

	_set_label("gold_time", gold_time_text)


def on_update_gold():
	if not _labels or not _session_active or time.monotonic() < _show_character_after:
		return

	try:
		character = OasisBot.get_character()
	except Exception:
		_set_label("gold", "Gold: Unavailable")
		return

	if character and character.get("name"):
		_set_gold_from_character(character)


def event_loop():
	global _secondary_refresh_after

	if not _labels or not _session_active or time.monotonic() < _show_character_after:
		return

	now = time.monotonic()
	try:
		character = OasisBot.get_character()
	except Exception:
		_set_label("name", "Character: Unavailable")
		_set_label("gold", "Gold: Unavailable")
		return

	if not character or not character.get("name"):
		_set_label("name", "Character: -")
		_set_label("gold", "Gold: -")
		_set_label("gold_time", "Gold time: -")
		_set_label("masteries", "Skill trees: -")
		return

	_set_label("name", "Character: {}".format(character.get("name") or "-"))
	_set_gold_from_character(character)

	if now >= _secondary_refresh_after:
		_update_gold_time()
		_update_masteries()
		_secondary_refresh_after = now + _secondary_refresh_interval
