using UnityEngine;
using UnityEngine.UI;

public class Animations : MonoBehaviour
{
    Animator _anim;
    public Text _animClipName;
    public GameObject _player;
    string _currentClipName;
    AnimatorClipInfo[] _currentClipInfo;

    void Start()
    {
        if (_player != null)
        {
            _anim = _player.GetComponent<Animator>();
        }
    }

    public void next()
    {
        _anim.SetTrigger("ToNext");
    }

    public void previous()
    {
        _anim.SetTrigger("ToPrevious");
    }

    void Update()
    {
        if (_anim == null || _animClipName == null)
        {
            return;
        }

        _currentClipInfo = _anim.GetCurrentAnimatorClipInfo(1);
        if (_currentClipInfo == null || _currentClipInfo.Length == 0)
        {
            _currentClipInfo = _anim.GetCurrentAnimatorClipInfo(0);
        }

        if (_currentClipInfo == null || _currentClipInfo.Length == 0 || _currentClipInfo[0].clip == null)
        {
            return;
        }

        _currentClipName = _currentClipInfo[0].clip.name;
        _animClipName.text = _currentClipName;
    }
}
